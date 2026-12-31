using System.Data;
using System.Data.SqlClient;
using MJCZone.DapperMatic.Tests.ProviderDDLTests;
using MJCZone.DapperMatic.Tests.ProviderFixtures;
using Xunit.Abstractions;

namespace MJCZone.DapperMatic.Tests.ProviderDMLTests;

/// <summary>
/// DapperMatic DML type mapping tests for SqlServer 2025.
/// </summary>
public class SqlServer_2025_DapperMaticDmlTests(SqlServer_2025_DatabaseFixture fixture, ITestOutputHelper output)
    : SqlServerDapperMaticDmlTests<SqlServer_2025_DatabaseFixture>(fixture, output) { }

/// <summary>
/// DapperMatic DML type mapping tests for SqlServer 2022.
/// </summary>
public class SqlServer_2022_DapperMaticDmlTests(SqlServer_2022_DatabaseFixture fixture, ITestOutputHelper output)
    : SqlServerDapperMaticDmlTests<SqlServer_2022_DatabaseFixture>(fixture, output) { }

/// <summary>
/// DapperMatic DML type mapping tests for SqlServer 2019.
/// </summary>
public class SqlServer_2019_DapperMaticDmlTests(SqlServer_2019_DatabaseFixture fixture, ITestOutputHelper output)
    : SqlServerDapperMaticDmlTests<SqlServer_2019_DatabaseFixture>(fixture, output) { }

/// <summary>
/// DapperMatic DML type mapping tests for SqlServer 2017.
/// </summary>
public class SqlServer_2017_DapperMaticDmlTests(SqlServer_2017_DatabaseFixture fixture, ITestOutputHelper output)
    : SqlServerDapperMaticDmlTests<SqlServer_2017_DatabaseFixture>(fixture, output) { }

/// <summary>
/// Abstract base class for SQL Server DML type mapping tests.
/// </summary>
/// <typeparam name="TDatabaseFixture">The database fixture type.</typeparam>
public abstract class SqlServerDapperMaticDmlTests<TDatabaseFixture>(TDatabaseFixture fixture, ITestOutputHelper output)
    : DapperMaticDmlTypeMappingTests(output),
        IClassFixture<TDatabaseFixture>,
        IDisposable
    where TDatabaseFixture : SqlServerDatabaseFixture
{
    static SqlServerDapperMaticDmlTests()
    {
        Providers.DatabaseMethodsProvider.RegisterFactory(
            nameof(ProfiledSqlServerMethodsFactory),
            new ProfiledSqlServerMethodsFactory()
        );
    }

    public override async Task<IDbConnection> OpenConnectionAsync()
    {
#pragma warning disable CS0618 // Type or member is obsolete
        var db = new Logging.DbLoggingConnection(
            new SqlConnection(fixture.ConnectionString),
            new Logging.TestLogger(Output, nameof(SqlConnection))
        );
#pragma warning restore CS0618 // Type or member is obsolete
        await db.OpenAsync();
        return db;
    }
}

// The other classes use the older driver, wrapped in a logging connection. This one uses the driver most applications
// use today, unwrapped, as an application would: type handlers decide what to do from the driver's own parameter type,
// and drivers differ in what they accept and return.

/// <summary>
/// DapperMatic DML type mapping tests for SQL Server 2022 through Microsoft.Data.SqlClient.
/// </summary>
public class SqlServer_2022_MicrosoftDataSqlClient_DapperMaticDmlTests(
    SqlServer_2022_DatabaseFixture fixture,
    ITestOutputHelper output
) : DapperMaticDmlTypeMappingTests(output), IClassFixture<SqlServer_2022_DatabaseFixture>
{
    public override async Task<IDbConnection> OpenConnectionAsync()
    {
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(fixture.ConnectionString)
        {
            TrustServerCertificate = true,
        };
        var db = new Microsoft.Data.SqlClient.SqlConnection(builder.ConnectionString);
        await db.OpenAsync();
        return db;
    }
}
