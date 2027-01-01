using Dapper;
using MJCZone.DapperMatic.Security;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// Gets a connection string that allows user variables, for the MySQL and MariaDB session tests, or null.
    /// </summary>
    protected virtual string? SessionConnectionString => null;

    /// <summary>
    /// The next user of a pooled MySQL connection does not read the session values of the last one: MySqlConnector
    /// resets the connection, and MySql.Data, which by default does not, is refused.
    /// </summary>
    [Fact]
    protected virtual async Task Session_values_do_not_reach_the_next_user_of_a_pooled_mysql_connection_Async()
    {
        if (SessionConnectionString is not { } connectionString)
        {
            return; // MySQL and MariaDB
        }

        connectionString += ";Maximum Pool Size=1";
        using (var unsafeDb = new MySql.Data.MySqlClient.MySqlConnection(connectionString))
        {
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => DmSession.SetAsync(unsafeDb, [new("dm_tenant", "t1")]));
            Assert.Contains("ConnectionReset=True", refused.Message);
        }

        await SetThenReadAsync(() => new MySql.Data.MySqlClient.MySqlConnection(connectionString + ";ConnectionReset=True"), pooled: true);
        await SetThenReadAsync(() => new MySql.Data.MySqlClient.MySqlConnection(connectionString + ";Pooling=False"), pooled: false);
        await SetThenReadAsync(() => new MySqlConnector.MySqlConnection(connectionString), pooled: true);

        static async Task SetThenReadAsync(Func<System.Data.Common.DbConnection> open, bool pooled)
        {
            const string read = "SELECT CAST(@dm_tenant AS CHAR)";
            long session;
            using (var db = open())
            {
                await DmSession.SetAsync(db, [new("dm_tenant", "t1")]);
                Assert.Equal("t1", await db.ExecuteScalarAsync<string>(read));
                session = await db.ExecuteScalarAsync<long>("SELECT CONNECTION_ID()");
            }

            using var next = open();
            await next.OpenAsync();
            Assert.Equal(pooled, session == await next.ExecuteScalarAsync<long>("SELECT CONNECTION_ID()"));
            Assert.Null(await next.ExecuteScalarAsync<string>(read));
        }
    }

    /// <summary>
    /// Values set on a connection's session, as the database's own row-level security reads them.
    /// </summary>
    [Fact]
    protected virtual async Task Session_values_are_read_by_the_database_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        Assert.Equal(provider != DbProviderType.Sqlite, db.SupportsSessionValues());
        if (provider == DbProviderType.Sqlite)
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => DmSession.SetAsync(db, [new("app.tenant_id", "t1")]));
            return;
        }

        if (provider == DbProviderType.MySql)
        {
            // The test connections do not allow user variables: the refusal says what to add.
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => DmSession.SetAsync(db, [new("dm_tenant", "t1")]));
            Assert.Contains("AllowUserVariables=True", refused.Message);
            return;
        }

        var (name, read) = provider switch
        {
            DbProviderType.PostgreSql => ("app.dm_tenant", "SELECT current_setting('app.dm_tenant', true)"),
            DbProviderType.SqlServer => ("dm_tenant", "SELECT CAST(SESSION_CONTEXT(N'dm_tenant') AS nvarchar(100))"),
            _ => throw new NotSupportedException(),
        };

        await DmSession.SetAsync(db, [new(name, new[] { 2, 3, 5 })]);
        Assert.Equal("2,3,5", await db.ExecuteScalarAsync<string>(read));

        // A date is text that the database reads in one way only, also as the type datetime of SQL Server
        var date = new DateTime(2026, 2, 1, 13, 4, 5);
        await DmSession.SetAsync(db, [new($"{name}_date", date)]);
        read = read.Replace("dm_tenant", "dm_tenant_date", StringComparison.Ordinal);
        var type = provider == DbProviderType.SqlServer ? "datetime" : "timestamp";
        Assert.Equal(date, await db.ExecuteScalarAsync<DateTime>($"SELECT CAST(({read}) AS {type})"));

        if (provider == DbProviderType.PostgreSql)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => DmSession.SetAsync(db, [new("tenant", "x")]));
        }
    }
}
