using System.Data;
using System.Data.SQLite;
using MJCZone.DapperMatic.Tests.ProviderDDLTests;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDMLTests;

/// <summary>
/// DapperMatic DML type mapping tests for SQLite 3.
/// </summary>
public class SQLite_3_DapperMaticDmlTests(ITestOutputHelper output)
    : DapperMaticDmlTypeMappingTests(output),
        IDisposable
{
    static SQLite_3_DapperMaticDmlTests()
    {
        Providers.DatabaseMethodsProvider.RegisterFactory(
            nameof(ProfiledSqLiteMethodsFactory),
            new ProfiledSqLiteMethodsFactory()
        );
    }

    private const string DatabaseFileName = "sqlite_dml_tests.sqlite";

    public override async Task<IDbConnection> OpenConnectionAsync()
    {
        if (File.Exists(DatabaseFileName))
        {
            File.Delete(DatabaseFileName);
        }

        // System.Data.SQLite converts a real to a decimal itself, which .NET 11 does exactly: 12.34 is read as
        // 12.339999999999999857891452848. Applications on .NET 11 need this setting; .NET 10 works without it.
#if NET11_0_OR_GREATER
        const string flags = "Flags=Default,GetDecimalAsText;";
#else
        const string flags = "";
#endif
        var db = new Logging.DbLoggingConnection(
            new SQLiteConnection($"Data Source={DatabaseFileName};Version=3;BinaryGuid=False;{flags}"),
            new Logging.TestLogger(Output, nameof(SQLiteConnection))
        );
        await db.OpenAsync();
        return db;
    }

    public override void Dispose()
    {
        if (File.Exists(DatabaseFileName))
        {
            File.Delete(DatabaseFileName);
        }

        base.Dispose();
        GC.SuppressFinalize(this);
    }
}
