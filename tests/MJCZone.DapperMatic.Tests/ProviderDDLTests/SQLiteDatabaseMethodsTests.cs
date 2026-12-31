using System.Data;
using System.Data.SQLite;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

/// <summary>
/// Tests of what only SQLite has. The classes of both drivers run them.
/// </summary>
public abstract partial class SQLiteDatabaseMethodsTests(ITestOutputHelper output) : DatabaseMethodsTests(output) { }

public class SQLite_3_DatabaseMethodsTests(ITestOutputHelper output)
    : SQLiteDatabaseMethodsTests(output),
        IDisposable
{
    static SQLite_3_DatabaseMethodsTests()
    {
        Providers.DatabaseMethodsProvider.RegisterFactory(
            nameof(ProfiledSqLiteMethodsFactory),
            new ProfiledSqLiteMethodsFactory()
        );
    }

    public override async Task<IDbConnection> OpenConnectionAsync()
    {
        if (File.Exists("sqlite_tests.sqlite"))
        {
            File.Delete("sqlite_tests.sqlite");
        }

        return await OpenAnotherConnectionAsync();
    }

    public override async Task<IDbConnection> OpenAnotherConnectionAsync()
    {
        var db = new Logging.DbLoggingConnection(
            new SQLiteConnection("Data Source=sqlite_tests.sqlite;Version=3;BinaryGuid=False;"),
            new Logging.TestLogger(Output, nameof(SQLiteConnection))
        );
        await db.OpenAsync();
        return db;
    }

    public override void Dispose()
    {
        // Clear all connection pools to release file locks
        SQLiteConnection.ClearAllPools();

        // Give the OS a moment to release the file lock
        System.Threading.Thread.Sleep(100);

        if (File.Exists("sqlite_tests.sqlite"))
        {
            try
            {
                File.Delete("sqlite_tests.sqlite");
            }
            catch (IOException)
            {
                // File might still be locked, ignore
            }
        }

        base.Dispose();
    }
}

public class ProfiledSqLiteMethodsFactory : Providers.Sqlite.SqliteMethodsFactory
{
    public override bool SupportsConnectionCustom(IDbConnection db) =>
        db is Logging.DbLoggingConnection loggedDb && loggedDb.Inner is SQLiteConnection;
}
