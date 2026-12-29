using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// What is for one database is ignored on the others, and the plan says so. Each has its own tests.
    /// </summary>
    [Fact]
    protected virtual async Task Elements_for_another_database_are_ignored_and_listed_Async()
    {
        const string ledger = "mg_ledger_elements";
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        (DbProviderType Provider, Func<object> GetMethods)[] methods =
        [
            (DbProviderType.PostgreSql, () => db.PostgreSql()),
            (DbProviderType.SqlServer, () => db.SqlServer()),
            (DbProviderType.MySql, () => db.MySql()),
        ];
        foreach (var (other, getMethods) in methods)
        {
            if (other == provider)
            {
                Assert.NotNull(getMethods());
            }
            else
            {
                Assert.Throws<NotSupportedException>(getMethods);
            }
        }

        var elements = DmTableFactory.GetTable(typeof(ElementsModel)).ProviderElements;
        Assert.Equal(8, elements.Count);
        var others = elements.Where(e => e.ProviderType != provider).ToList();
        var table = new DmTable(null, "mg_elements", [new DmColumn(null, "mg_elements", "id", typeof(int), isPrimaryKey: true)])
        {
            ProviderElements = [.. others],
        };
        await ResetMigrationTablesAsync(db, ledger, "mg_elements");
        var migrator = new DmMigrator(new DmMigrationOptions { TableStateTableName = ledger }).AddTable(table);
        var result = await migrator.MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Equal(others, result.Tables[0].Reconciliation!.IgnoredProviderElements);
        Assert.Empty(result.Tables[0].Reconciliation!.ProviderElementChanges);

        // The messages name them too, unless that is turned off. The result lists them either way.
        foreach (var logIgnored in new[] { true, false })
        {
            var events = new List<DmMigrationEvent>();
            var options = new DmMigrationOptions
            {
                TableStateTableName = ledger,
                LogIgnoredProviderElements = logIgnored,
                Log = events.Add,
            };
            result = await new DmMigrator(options).AddTable(table).MigrateAsync(db, force: true);
            Assert.Equal(others, result.Tables[0].Reconciliation!.IgnoredProviderElements);
            var message = Assert.Single(events, e => e.Kind == DmMigrationEventKind.TableReconciled).Message;
            Assert.Equal(logIgnored, message.Contains("for another database", StringComparison.Ordinal));
        }

        var plan = await db.GetTableReconciliationPlanAsync(table, applySafeAlterations: true, applyDrops: true);
        Assert.False(plan.HasChanges);
        Assert.Equal(others, plan.IgnoredProviderElements);
        Assert.Equal(others, (await db.ReconcileTableAsync(table)).IgnoredProviderElements);
    }

    [DmTable(null, "mg_elements")]
    [DmPostgreSqlRowSecurity]
    [DmPostgreSqlPolicy("org", Using = "id > 0")]
    [DmPostgreSqlGrant("app", DmPostgreSqlTablePrivileges.Select)]
    [DmSqlServerPolicy(Filter = "id > 0")]
    [DmSqlServerDroppedPolicies("old")]
    [DmSqlServerGrant("app", DmSqlServerTablePrivileges.Select)]
    [DmMySqlFilteredView("mg_elements_view", Where = "id > 0")]
    [DmMySqlGrant("app", DmMySqlTablePrivileges.Select, On = "mg_elements_view")]
    public class ElementsModel
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }
}
