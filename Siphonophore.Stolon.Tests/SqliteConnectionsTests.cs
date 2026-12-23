using System;
using System.Data.Common;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="SqliteConnections"/> opens a database with its settings and replaces one that cannot be used.</summary>
public sealed class SqliteConnectionsTests : IDisposable
{
    private readonly string _dir = Path.Join(Path.GetTempPath(), "stolon-sqlite-" + Guid.NewGuid().ToString("N"));

    public SqliteConnectionsTests() => Directory.CreateDirectory(_dir);

    private string DbPath => Path.Join(_dir, "test.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private SqliteConnection Open(bool readOnly = false)
        => SqliteConnections.Open(new SqliteConnection("Data Source=" + DbPath), readOnly);

    private static string Read(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!;
    }

    private static SchemaAction Prepare(SqliteConnection connection, int version)
        => DatabaseSchema.Open(connection, version, version, c => Read(c, "CREATE TABLE Items (Id INTEGER PRIMARY KEY); SELECT 1"), (_, _) => true);

    private SqliteConnection OpenOrReplace(int version)
        => SqliteConnections.OpenOrReplace(DbPath, () => Open(), c => Prepare(c, version), ex => ex is SqliteException { SqliteErrorCode: 11 or 26 }, 2, NullLogger.Instance, SqliteConnection.ClearAllPools);

    /// <summary>
    /// A writer logs ahead and waits for others, and a reader refuses to write.
    /// True: readers never block on the writer, and cannot change anything.
    /// False: a busy database would fail at once.
    /// </summary>
    [Fact]
    public void Open_SetsTheConnection()
    {
        using var writer = Open();
        using var reader = Open(readOnly: true);

        Assert.Equal("wal", Read(writer, "PRAGMA journal_mode"));
        Assert.Equal("5000", Read(writer, "PRAGMA busy_timeout"));
        Assert.Equal("1", Read(writer, "PRAGMA synchronous"));
        Assert.Throws<SqliteException>(() => Read(reader, "CREATE TABLE T (Id INTEGER)"));
    }

    /// <summary>
    /// A damaged database and one from a newer build are moved aside, and a good one is kept.
    /// True: the plugin starts, and the old file can be recovered.
    /// False: a bad file would stop the plugin or be lost.
    /// </summary>
    [Fact]
    public void OpenOrReplace_ReplacesOnlyWhatCannotBeUsed()
    {
        File.WriteAllText(DbPath, new string('x', 4096));
        using (var first = OpenOrReplace(2))
        {
            Assert.Equal("0", Read(first, "SELECT COUNT(*) FROM Items"));
            Read(first, "INSERT INTO Items VALUES (1); SELECT 1");
        }

        using (var again = OpenOrReplace(2))
        {
            Assert.Equal("1", Read(again, "SELECT COUNT(*) FROM Items"));
        }

        using (var older = OpenOrReplace(1))
        {
            Assert.Equal("0", Read(older, "SELECT COUNT(*) FROM Items"));
        }

        Assert.Single(Directory.GetFiles(_dir, "test.db.corrupt-*"));
        Assert.Single(Directory.GetFiles(_dir, "test.db.newer-*"));
    }

    /// <summary>
    /// A failure that is not damage is thrown.
    /// True: a locked or denied database is left alone.
    /// False: a passing failure would throw good data away.
    /// </summary>
    [Fact]
    public void OpenOrReplace_OtherFailures_AreThrown()
    {
        OpenOrReplace(1).Dispose();

        Assert.Throws<InvalidOperationException>(() => SqliteConnections.OpenOrReplace(
            DbPath,
            () => Open(),
            _ => throw new InvalidOperationException(),
            _ => true,
            2,
            NullLogger.Instance));
        Assert.Empty(Directory.GetFiles(_dir, "test.db.*-2*"));
        Assert.True(File.Exists(DbPath));
    }
}
