using System;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;

namespace Siphonophore.Stolon;

/// <summary>
/// Opens a plugin's SQLite connections the same way each time, and replaces a database that cannot be used.
/// </summary>
/// <remarks>It works on <see cref="DbConnection"/>, so the plugin chooses the SQLite package and builds the connection string. <see cref="DatabaseSchema"/> versions what is inside.</remarks>
public static class SqliteConnections
{
    private static readonly TimeSpan DefaultBusyTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Opens a connection and sets how it waits and writes. The connection is disposed when any of it fails.
    /// </summary>
    /// <param name="connection">A closed connection.</param>
    /// <param name="readOnly">Whether the connection refuses every write. The journal is then left as it is.</param>
    /// <param name="busyTimeout">How long a statement waits for another writer, or <c>null</c> for 5 seconds.</param>
    /// <typeparam name="T">The connection type.</typeparam>
    /// <returns>The same connection, open. A writer uses write ahead logging, so readers never wait for it.</returns>
    public static T Open<T>(T connection, bool readOnly = false, TimeSpan? busyTimeout = null)
        where T : DbConnection
    {
        ArgumentNullException.ThrowIfNull(connection);
        try
        {
            connection.Open();
            var wait = ((long)(busyTimeout ?? DefaultBusyTimeout).TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
            Execute(connection, "PRAGMA busy_timeout=" + wait + (readOnly ? "; PRAGMA query_only=1;" : "; PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;"));
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Opens a database and brings it to this build's schema. One that is damaged or from a newer build is moved aside, and a new one is made in its place.
    /// </summary>
    /// <remarks>
    /// Any other failure, such as a locked file, is thrown and the database is left alone.
    /// The move closes this connection first. Pass <paramref name="release"/> when others hold the file, such as a pool of readers.
    /// </remarks>
    /// <param name="databasePath">The database file.</param>
    /// <param name="open">Gives an open connection to the file, such as through <see cref="Open{T}"/>.</param>
    /// <param name="prepare">Brings the schema up to date, through <see cref="DatabaseSchema.Open"/>.</param>
    /// <param name="isDamaged">Says whether a failure means the file is damaged. For Microsoft.Data.Sqlite that is an error code of 11 or 26.</param>
    /// <param name="keep">How many files moved aside to keep.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="release">Closes every other connection to the file before it is moved, or <c>null</c>.</param>
    /// <typeparam name="T">The connection type.</typeparam>
    /// <returns>The open connection.</returns>
    /// <exception cref="IOException">The database cannot be used, and could not be moved aside or replaced.</exception>
    public static T OpenOrReplace<T>(
        string databasePath,
        Func<T> open,
        Func<T, SchemaAction> prepare,
        Func<DbException, bool> isDamaged,
        int keep,
        ILogger logger,
        Action? release = null)
        where T : DbConnection
    {
        ArgumentException.ThrowIfNullOrEmpty(databasePath);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(isDamaged);
        ArgumentNullException.ThrowIfNull(logger);

        var (connection, action) = TryOpen(open, prepare, isDamaged, logger);
        if (connection is not null)
        {
            return connection;
        }

        release?.Invoke();
        DatabaseSchema.SetAside(databasePath, action == SchemaAction.TooNew ? "newer" : "corrupt", keep, logger);
        if (File.Exists(databasePath))
        {
            throw new IOException("The database " + databasePath + " cannot be used and could not be moved aside.");
        }

        return TryOpen(open, prepare, isDamaged, logger).Connection
            ?? throw new IOException("A new database could not be made at " + databasePath + ".");
    }

    private static (T? Connection, SchemaAction Action) TryOpen<T>(Func<T> open, Func<T, SchemaAction> prepare, Func<DbException, bool> isDamaged, ILogger logger)
        where T : DbConnection
    {
        T? connection = null;
        SchemaAction action;
        try
        {
            connection = open();
            action = prepare(connection);
            if (action is not (SchemaAction.TooNew or SchemaAction.MigrationFailed))
            {
                return (connection, action);
            }
        }
        catch (DbException ex) when (isDamaged(ex))
        {
            logger.LogWarning(ex, "The database is damaged");
            action = SchemaAction.MigrationFailed;
        }
        catch
        {
            connection?.Dispose();
            throw;
        }

        connection?.Dispose();
        return (null, action);
    }

    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "Only fixed pragmas and an integer are passed.")]
    private static void Execute(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
