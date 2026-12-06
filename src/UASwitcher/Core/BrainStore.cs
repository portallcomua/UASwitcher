using Microsoft.Data.Sqlite;
namespace UASwitcher.Core;
public sealed class BrainStore : IDisposable
{
    private readonly SqliteConnection _db;
    public BrainStore(string path)
    {
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        _db.Open();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            CREATE TABLE IF NOT EXISTS brain_rules (
                id INTEGER PRIMARY KEY, raw_token TEXT NOT NULL, source_layout TEXT NOT NULL,
                target_layout TEXT NOT NULL, corrected_text TEXT NOT NULL,
                verdict TEXT NOT NULL CHECK(verdict IN ('REPLACE','KEEP','BLOCK_RU')),
                hits_count INTEGER NOT NULL DEFAULT 0, source TEXT NOT NULL,
                locked_by_user INTEGER NOT NULL DEFAULT 0,
                created_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                UNIQUE(raw_token, source_layout, target_layout)
            );
            CREATE INDEX IF NOT EXISTS idx_brain_lookup ON brain_rules(raw_token, source_layout);
            """;
        cmd.ExecuteNonQuery();
    }
    public void Dispose() => _db.Dispose();
}