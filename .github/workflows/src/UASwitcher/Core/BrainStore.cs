using Microsoft.Data.Sqlite;
using System.Collections.Concurrent;

namespace UASwitcher.Core;

public sealed class BrainStore : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly object _dbLock = new();
    private readonly ConcurrentDictionary<string, BrainRule> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _undoCounts = new(StringComparer.Ordinal);
    private readonly BlockingCollection<Action> _writeQueue = new(boundedCapacity: 1024);
    private readonly Thread _writerThread;
    private volatile bool _disposed;

    public BrainStore(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        _db.Open();
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                CREATE TABLE IF NOT EXISTS brain_rules(
                    id INTEGER PRIMARY KEY,raw_token TEXT NOT NULL,source_layout TEXT NOT NULL,target_layout TEXT NOT NULL,
                    corrected_text TEXT NOT NULL,verdict TEXT NOT NULL CHECK(verdict IN ('REPLACE','KEEP','BLOCK_RU')),
                    hits_count INTEGER NOT NULL DEFAULT 0,source TEXT NOT NULL,locked_by_user INTEGER NOT NULL DEFAULT 0,
                    created_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    UNIQUE(raw_token,source_layout,target_layout));
                CREATE INDEX IF NOT EXISTS idx_brain_lookup ON brain_rules(raw_token,source_layout);
                CREATE TABLE IF NOT EXISTS brain_feedback(
                    raw_token TEXT NOT NULL,source_layout TEXT NOT NULL,target_layout TEXT NOT NULL,
                    undo_count INTEGER NOT NULL DEFAULT 0,PRIMARY KEY(raw_token,source_layout,target_layout));
                """;
            cmd.ExecuteNonQuery();
        }

        foreach (var rule in LoadHotRules(100000))
            _cache[Key(rule.RawToken, rule.SourceLayout, rule.TargetLayout)] = rule;
        foreach (var fb in LoadFeedback())
            _undoCounts[Key(fb.RawToken, fb.SourceLayout, fb.TargetLayout)] = fb.UndoCount;

        _writerThread = new Thread(RunWriterLoop)
        {
            IsBackground = true,
            Name = "UASwitcher.BrainWriter"
        };
        _writerThread.Start();
    }

    private void RunWriterLoop()
    {
        foreach (var work in _writeQueue.GetConsumingEnumerable())
        {
            try { work(); }
            catch (Exception ex) { HookDiagnostics.Record("BRAIN_ERR", ex.Message); }
        }
    }

    private static string Key(string raw, string source, string target) =>
        source + "\u001f" + target + "\u001f" + raw.ToUpperInvariant();

    public BrainRule? Find(string raw, string sourceLayout, string targetLayout)
        => _cache.TryGetValue(Key(raw, sourceLayout, targetLayout), out var rule) ? rule : null;

    public void EnqueueUpsert(BrainRule rule)
    {
        var key = Key(rule.RawToken, rule.SourceLayout, rule.TargetLayout);
        _cache.TryGetValue(key, out var existing);
        if (existing?.LockedByUser == true && rule.Source != "USER_QUICK_REPLACE")
            return;
        var hits = (existing?.HitsCount ?? 0) + rule.HitsCount;
        _cache[key] = rule with { HitsCount = hits };
        if (_disposed) return;
        try { _writeQueue.TryAdd(() => UpsertDbOnly(rule)); }
        catch { }
    }

    public void EnqueueRegisterUndo(string raw, string sourceLayout, string targetLayout)
    {
        var key = Key(raw, sourceLayout, targetLayout);
        var count = _undoCounts.AddOrUpdate(key, 1, (_, cur) => cur + 1);
        if (count >= 2)
            _cache[key] = new BrainRule(raw, sourceLayout, targetLayout, raw, "KEEP", 0, "USER_MANUAL", true);
        if (_disposed) return;
        try { _writeQueue.TryAdd(() => RegisterUndo(raw, sourceLayout, targetLayout)); }
        catch { }
    }

    public void Upsert(BrainRule rule)
    {
        lock (_dbLock)
        {
            var key = Key(rule.RawToken, rule.SourceLayout, rule.TargetLayout);
            _cache.TryGetValue(key, out var existing);
            if (existing?.LockedByUser == true && rule.Source != "USER_QUICK_REPLACE") return;
            var hits = (existing?.HitsCount ?? 0) + rule.HitsCount;
            var stored = rule with { HitsCount = hits };
            UpsertDbOnly(rule);
            _cache[key] = stored;
        }
    }

    private void UpsertDbOnly(BrainRule rule)
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO brain_rules(raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user)
                VALUES($raw,$source,$target,$fixed,$verdict,$hits,$origin,$locked)
                ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET
                    corrected_text=excluded.corrected_text,verdict=excluded.verdict,source=excluded.source,
                    hits_count=brain_rules.hits_count+excluded.hits_count,locked_by_user=excluded.locked_by_user,updated_utc=CURRENT_TIMESTAMP
                WHERE brain_rules.locked_by_user=0 OR excluded.source='USER_QUICK_REPLACE';
                """;
            cmd.Parameters.AddWithValue("$raw", rule.RawToken);
            cmd.Parameters.AddWithValue("$source", rule.SourceLayout);
            cmd.Parameters.AddWithValue("$target", rule.TargetLayout);
            cmd.Parameters.AddWithValue("$fixed", rule.CorrectedText);
            cmd.Parameters.AddWithValue("$verdict", rule.Verdict);
            cmd.Parameters.AddWithValue("$hits", rule.HitsCount);
            cmd.Parameters.AddWithValue("$origin", rule.Source);
            cmd.Parameters.AddWithValue("$locked", rule.LockedByUser ? 1 : 0);
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteQuickReplacement(string rawToken)
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM brain_rules WHERE raw_token=$raw COLLATE NOCASE AND source='USER_QUICK_REPLACE'";
            cmd.Parameters.AddWithValue("$raw", rawToken);
            cmd.ExecuteNonQuery();
            foreach (var source in new[] { "UK", "EN" })
                foreach (var target in new[] { "UK", "EN" })
                    _cache.TryRemove(Key(rawToken, source, target), out _);
        }
    }

    public IReadOnlyList<BrainRule> LoadQuickReplacements()
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user FROM brain_rules WHERE source='USER_QUICK_REPLACE' ORDER BY raw_token COLLATE NOCASE";
            using var reader = cmd.ExecuteReader();
            var list = new List<BrainRule>();
            while (reader.Read())
                list.Add(new BrainRule(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetInt32(5), reader.GetString(6), reader.GetBoolean(7)));
            return list;
        }
    }

    public void RegisterHit(string raw, string sourceLayout, string targetLayout)
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE brain_rules SET hits_count=hits_count+1,updated_utc=CURRENT_TIMESTAMP WHERE raw_token=$raw AND source_layout=$source AND target_layout=$target AND locked_by_user=0";
            cmd.Parameters.AddWithValue("$raw", raw);
            cmd.Parameters.AddWithValue("$source", sourceLayout);
            cmd.Parameters.AddWithValue("$target", targetLayout);
            cmd.ExecuteNonQuery();
            var key = Key(raw, sourceLayout, targetLayout);
            if (_cache.TryGetValue(key, out var rule) && !rule.LockedByUser)
                _cache[key] = rule with { HitsCount = rule.HitsCount + 1 };
        }
    }

    public int RegisterUndo(string raw, string sourceLayout, string targetLayout)
    {
        lock (_dbLock)
        {
            using var tx = _db.BeginTransaction();
            using (var cmd = _db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO brain_feedback(raw_token,source_layout,target_layout,undo_count) VALUES($raw,$source,$target,1)
                    ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET undo_count=undo_count+1;
                    """;
                cmd.Parameters.AddWithValue("$raw", raw);
                cmd.Parameters.AddWithValue("$source", sourceLayout);
                cmd.Parameters.AddWithValue("$target", targetLayout);
                cmd.ExecuteNonQuery();
            }
            int count;
            using (var cmd = _db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT undo_count FROM brain_feedback WHERE raw_token=$raw AND source_layout=$source AND target_layout=$target";
                cmd.Parameters.AddWithValue("$raw", raw);
                cmd.Parameters.AddWithValue("$source", sourceLayout);
                cmd.Parameters.AddWithValue("$target", targetLayout);
                count = Convert.ToInt32(cmd.ExecuteScalar());
            }
            if (count >= 2)
            {
                using var cmd = _db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO brain_rules(raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user)
                    VALUES($raw,$source,$target,$raw,'KEEP',0,'USER_MANUAL',1)
                    ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET
                        verdict='KEEP',locked_by_user=1,updated_utc=CURRENT_TIMESTAMP;
                    """;
                cmd.Parameters.AddWithValue("$raw", raw);
                cmd.Parameters.AddWithValue("$source", sourceLayout);
                cmd.Parameters.AddWithValue("$target", targetLayout);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
            var key = Key(raw, sourceLayout, targetLayout);
            _undoCounts[key] = count;
            if (count >= 2)
                _cache[key] = new BrainRule(raw, sourceLayout, targetLayout, raw, "KEEP", 0, "USER_MANUAL", true);
            return count;
        }
    }

    public IReadOnlyList<BrainFeedback> LoadFeedback()
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT raw_token,source_layout,target_layout,undo_count FROM brain_feedback";
            using var reader = cmd.ExecuteReader();
            var list = new List<BrainFeedback>();
            while (reader.Read())
                list.Add(new BrainFeedback(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3)));
            return list;
        }
    }

    public void ImportFeedback(IEnumerable<BrainFeedback> feedback)
    {
        lock (_dbLock)
        {
            using var tx = _db.BeginTransaction();
            foreach (var item in feedback)
            {
                if (string.IsNullOrWhiteSpace(item.RawToken) || item.UndoCount < 1) continue;
                using var cmd = _db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO brain_feedback(raw_token,source_layout,target_layout,undo_count)
                    VALUES($raw,$source,$target,$count)
                    ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET undo_count=MAX(brain_feedback.undo_count,excluded.undo_count);
                    """;
                cmd.Parameters.AddWithValue("$raw", item.RawToken);
                cmd.Parameters.AddWithValue("$source", item.SourceLayout);
                cmd.Parameters.AddWithValue("$target", item.TargetLayout);
                cmd.Parameters.AddWithValue("$count", item.UndoCount);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public IReadOnlyList<BrainRule> LoadHotRules(int limit = 10000)
    {
        lock (_dbLock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user FROM brain_rules ORDER BY hits_count DESC LIMIT $limit";
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100000));
            using var reader = cmd.ExecuteReader();
            var rules = new List<BrainRule>();
            while (reader.Read())
                rules.Add(new BrainRule(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetInt32(5), reader.GetString(6), reader.GetBoolean(7)));
            return rules;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _writeQueue.CompleteAdding();
            _writerThread.Join(1500);
        }
        catch { }
        lock (_dbLock) _db.Dispose();
        _writeQueue.Dispose();
    }
}

public sealed record BrainRule(string RawToken, string SourceLayout, string TargetLayout, string CorrectedText, string Verdict, int HitsCount, string Source, bool LockedByUser);
public sealed record BrainFeedback(string RawToken, string SourceLayout, string TargetLayout, int UndoCount);
