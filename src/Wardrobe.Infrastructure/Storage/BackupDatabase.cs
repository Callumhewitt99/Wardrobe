using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wardrobe.Infrastructure.Persistence;

namespace Wardrobe.Infrastructure.Storage;

internal static class BackupDatabase
{
    internal static string ExpectedSchema(WardrobeDbContext model)
    {
        using var database = Open(":memory:", SqliteOpenMode.ReadWriteCreate);
        Execute(database, model.Database.GenerateCreateScript());
        return Schema(database);
    }

    internal static void MakeSnapshot(string source, string destination)
    {
        using var existing = Open(source, SqliteOpenMode.ReadOnly);
        using var copy = Open(destination, SqliteOpenMode.ReadWriteCreate);
        existing.BackupDatabase(copy);
        using var journal = copy.CreateCommand();
        journal.CommandText = "PRAGMA journal_mode = DELETE;";
        if (!string.Equals(journal.ExecuteScalar() as string, "delete", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Could not produce a standalone SQLite snapshot.");
    }

    internal static IReadOnlyDictionary<string, BackupFile> Inspect(string path, string expectedSchema, bool redactCredentials)
    {
        using var database = Open(path, redactCredentials ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly);
        if (!string.Equals(Schema(database), expectedSchema, StringComparison.Ordinal))
            throw new InvalidOperationException("The database schema differs from this release. Use a compatible release for the backup or restore.");
        using var command = database.CreateCommand();
        command.CommandText = "PRAGMA quick_check;";
        if (!string.Equals(command.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
            throw new InvalidOperationException("SQLite reported an integrity problem.");
        command.CommandText = "PRAGMA foreign_key_check;";
        using (var violations = command.ExecuteReader())
            if (violations.Read()) throw new InvalidOperationException("SQLite reported an invalid reference.");
        command.CommandText = "SELECT COUNT(*) FROM Owners;";
        if (command.ExecuteScalar() is not 1L)
            throw new InvalidOperationException("A backup must contain exactly one configured owner.");

        if (redactCredentials)
        {
            // This connection targets the staged copy. Compact it so old verifiers and sessions do not remain in free pages.
            Execute(database, """
                PRAGMA secure_delete = ON;
                BEGIN;
                DELETE FROM OwnerSessions;
                UPDATE Owners SET PasswordHash = '', SecurityStamp = '00000000-0000-0000-0000-000000000000';
                COMMIT;
                VACUUM;
                """);
        }
        command.CommandText = "SELECT (SELECT COUNT(*) FROM OwnerSessions) + (SELECT COUNT(*) FROM Owners WHERE PasswordHash <> '');";
        if (command.ExecuteScalar() is not 0L)
            throw new InvalidOperationException("Backup sessions and password verifiers must be excluded.");
        command.CommandText = "SELECT StorageKey, ByteCount, Sha256 FROM ClothingImages ORDER BY StorageKey;";
        var assets = new Dictionary<string, BackupFile>(StringComparer.Ordinal);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var file = new BackupFile(reader.GetString(0), reader.GetInt64(1), reader.GetString(2).ToLowerInvariant());
            if (!assets.TryAdd(file.Path, file) && assets[file.Path] != file)
                throw new InvalidOperationException("The database has conflicting image references.");
        }
        return assets;
    }

    private static string Schema(SqliteConnection database)
    {
        using var command = database.CreateCommand();
        command.CommandText = """
            SELECT type, name, tbl_name, sql
            FROM sqlite_schema WHERE substr(name, 1, 7) <> 'sqlite_'
            ORDER BY type, name;
            """;
        var objects = new List<string[]>();
        using (var reader = command.ExecuteReader())
            while (reader.Read()) objects.Add([reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3).Replace("\r\n", "\n").Trim()]);
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            UserVersion = command.ExecuteScalar(),
            Objects = objects
        })));
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, ForeignKeys = true, DefaultTimeout = 15
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static void Execute(SqliteConnection database, string sql)
    {
        using var command = database.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
