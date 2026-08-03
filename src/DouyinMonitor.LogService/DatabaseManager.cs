using Microsoft.Data.Sqlite;
using Dapper;

namespace DouyinMonitor.LogService;

/// <summary>
/// Manages SQLite database for structured log storage and alert history.
/// </summary>
public class DatabaseManager
{
    private readonly string _connectionString;

    public DatabaseManager(string dbPath)
    {
        _connectionString = $"Data Source={dbPath}";
    }

    public async Task InitializeAsync()
    {
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        // Create tables
        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS alert_history (
                id          TEXT PRIMARY KEY,
                window_id   TEXT NOT NULL,
                alert_type  TEXT NOT NULL,
                title       TEXT,
                detail      TEXT,
                confidence  REAL,
                screenshot  TEXT,
                status      TEXT NOT NULL,
                trace_id    TEXT NOT NULL,
                created_at  TEXT NOT NULL,
                pushed_at   TEXT,
                resolved_at TEXT
            );
        """);

        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS run_log (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                timestamp   TEXT NOT NULL,
                level       TEXT NOT NULL,
                module      TEXT NOT NULL,
                error_code  TEXT,
                message     TEXT NOT NULL,
                trace_id    TEXT,
                exception   TEXT,
                context     TEXT
            );
        """);

        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS window_session (
                id          TEXT PRIMARY KEY,
                process_id  INTEGER,
                window_title TEXT,
                started_at  TEXT NOT NULL,
                ended_at    TEXT,
                total_alerts INTEGER DEFAULT 0
            );
        """);

        // Create indexes
        await conn.ExecuteAsync("CREATE INDEX IF NOT EXISTS idx_alert_history_created ON alert_history(created_at);");
        await conn.ExecuteAsync("CREATE INDEX IF NOT EXISTS idx_alert_history_status ON alert_history(status);");
        await conn.ExecuteAsync("CREATE INDEX IF NOT EXISTS idx_run_log_timestamp ON run_log(timestamp);");
        await conn.ExecuteAsync("CREATE INDEX IF NOT EXISTS idx_run_log_level ON run_log(level);");
        await conn.ExecuteAsync("CREATE INDEX IF NOT EXISTS idx_run_log_trace_id ON run_log(trace_id);");
    }

    public SqliteConnection CreateConnection() => new(_connectionString);
}
