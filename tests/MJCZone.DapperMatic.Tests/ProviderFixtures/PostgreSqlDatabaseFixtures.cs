using Testcontainers.PostgreSql;

namespace MJCZone.DapperMatic.Tests.ProviderFixtures;

public class PostgreSql_Postgres15_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgres15_DatabaseFixture()
        : base("postgres:15") { }
}

public class PostgreSql_Postgres16_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgres16_DatabaseFixture()
        : base("postgres:16") { }
}

public class PostgreSql_Postgres17_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgres17_DatabaseFixture()
        : base("postgres:17") { }
}

public class PostgreSql_Postgres18_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgres18_DatabaseFixture()
        : base("postgres:18") { }
}

public class PostgreSql_Postgis15_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgis15_DatabaseFixture()
        : base("postgis/postgis:15-3.4") { }
}

public class PostgreSql_Postgis16_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgis16_DatabaseFixture()
        : base("postgis/postgis:16-3.4") { }
}

public class PostgreSql_Postgis17_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgis17_DatabaseFixture()
        : base("postgis/postgis:17-3.5") { }
}

public class PostgreSql_Postgis18_DatabaseFixture : PostgreSqlDatabaseFixture
{
    public PostgreSql_Postgis18_DatabaseFixture()
        : base("postgis/postgis:18-3.6") { }
}

public abstract class PostgreSqlDatabaseFixture(string imageName) : DatabaseFixtureBase<PostgreSqlContainer>
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(imageName)
        .WithPassword("Strong_password_123!")
        .WithAutoRemove(true)
        .WithCleanUp(true)
        .Build();

    public override PostgreSqlContainer Container
    {
        get { return _container; }
    }
}
