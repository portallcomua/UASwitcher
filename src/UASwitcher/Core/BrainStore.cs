using Microsoft.Data.Sqlite;
namespace UASwitcher.Core;
public sealed class BrainStore : IDisposable
{
    private readonly SqliteConnection _db;
    public BrainStore(string path)
    {
        _db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path}.ToString());
        _db.Open();
        using var cmd=_db.CreateCommand();
        cmd.CommandText="""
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
    public BrainRule? Find(string raw,string sourceLayout,string targetLayout)
    {
        using var cmd=_db.CreateCommand();
        cmd.CommandText="SELECT raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user FROM brain_rules WHERE raw_token=$raw AND source_layout=$source AND target_layout=$target LIMIT 1";
        cmd.Parameters.AddWithValue("$raw",raw);cmd.Parameters.AddWithValue("$source",sourceLayout);cmd.Parameters.AddWithValue("$target",targetLayout);
        using var reader=cmd.ExecuteReader();
        return reader.Read()?new BrainRule(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(4),reader.GetInt32(5),reader.GetString(6),reader.GetBoolean(7)):null;
    }
    public void Upsert(BrainRule rule)
    {
        using var cmd=_db.CreateCommand();
        cmd.CommandText="""
            INSERT INTO brain_rules(raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user)
            VALUES($raw,$source,$target,$fixed,$verdict,$hits,$origin,$locked)
            ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET
                corrected_text=excluded.corrected_text,verdict=excluded.verdict,source=excluded.source,
                hits_count=brain_rules.hits_count+excluded.hits_count,updated_utc=CURRENT_TIMESTAMP
            WHERE brain_rules.locked_by_user=0;
            """;
        cmd.Parameters.AddWithValue("$raw",rule.RawToken);cmd.Parameters.AddWithValue("$source",rule.SourceLayout);
        cmd.Parameters.AddWithValue("$target",rule.TargetLayout);cmd.Parameters.AddWithValue("$fixed",rule.CorrectedText);
        cmd.Parameters.AddWithValue("$verdict",rule.Verdict);cmd.Parameters.AddWithValue("$hits",rule.HitsCount);
        cmd.Parameters.AddWithValue("$origin",rule.Source);cmd.Parameters.AddWithValue("$locked",rule.LockedByUser?1:0);
        cmd.ExecuteNonQuery();
    }
    public void RegisterHit(string raw,string sourceLayout,string targetLayout)
    {
        using var cmd=_db.CreateCommand();
        cmd.CommandText="UPDATE brain_rules SET hits_count=hits_count+1,updated_utc=CURRENT_TIMESTAMP WHERE raw_token=$raw AND source_layout=$source AND target_layout=$target AND locked_by_user=0";
        cmd.Parameters.AddWithValue("$raw",raw);cmd.Parameters.AddWithValue("$source",sourceLayout);cmd.Parameters.AddWithValue("$target",targetLayout);cmd.ExecuteNonQuery();
    }
    public int RegisterUndo(string raw,string sourceLayout,string targetLayout)
    {
        using var tx=_db.BeginTransaction();
        using(var cmd=_db.CreateCommand())
        {
            cmd.Transaction=tx;
            cmd.CommandText="""
                INSERT INTO brain_feedback(raw_token,source_layout,target_layout,undo_count) VALUES($raw,$source,$target,1)
                ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET undo_count=undo_count+1;
                """;
            cmd.Parameters.AddWithValue("$raw",raw);cmd.Parameters.AddWithValue("$source",sourceLayout);cmd.Parameters.AddWithValue("$target",targetLayout);cmd.ExecuteNonQuery();
        }
        int count;
        using(var cmd=_db.CreateCommand())
        {
            cmd.Transaction=tx;cmd.CommandText="SELECT undo_count FROM brain_feedback WHERE raw_token=$raw AND source_layout=$source AND target_layout=$target";
            cmd.Parameters.AddWithValue("$raw",raw);cmd.Parameters.AddWithValue("$source",sourceLayout);cmd.Parameters.AddWithValue("$target",targetLayout);
            count=Convert.ToInt32(cmd.ExecuteScalar());
        }
        if(count>=2)
        {
            using var cmd=_db.CreateCommand();cmd.Transaction=tx;
            cmd.CommandText="""
                INSERT INTO brain_rules(raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user)
                VALUES($raw,$source,$target,$raw,'KEEP',0,'USER_MANUAL',1)
                ON CONFLICT(raw_token,source_layout,target_layout) DO UPDATE SET
                    verdict='KEEP',locked_by_user=1,updated_utc=CURRENT_TIMESTAMP;
                """;
            cmd.Parameters.AddWithValue("$raw",raw);cmd.Parameters.AddWithValue("$source",sourceLayout);cmd.Parameters.AddWithValue("$target",targetLayout);cmd.ExecuteNonQuery();
        }
        tx.Commit();return count;
    }
    public IReadOnlyList<BrainRule> LoadHotRules(int limit=10000)
    {
        using var cmd=_db.CreateCommand();
        cmd.CommandText="SELECT raw_token,source_layout,target_layout,corrected_text,verdict,hits_count,source,locked_by_user FROM brain_rules ORDER BY hits_count DESC LIMIT $limit";
        cmd.Parameters.AddWithValue("$limit",Math.Clamp(limit,1,100000));
        using var reader=cmd.ExecuteReader();var rules=new List<BrainRule>();
        while(reader.Read())rules.Add(new BrainRule(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(4),reader.GetInt32(5),reader.GetString(6),reader.GetBoolean(7)));
        return rules;
    }
    public void Dispose()=>_db.Dispose();
}
public sealed record BrainRule(string RawToken,string SourceLayout,string TargetLayout,string CorrectedText,string Verdict,int HitsCount,string Source,bool LockedByUser);
