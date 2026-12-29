using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// What is for PostgreSQL only is ignored on the other databases, and the plan says so. PostgreSQL has its own tests.
    /// </summary>
    [Fact]
    protected virtual async Task Elements_for_another_database_are_ignored_and_listed_Async()
    {
        const string ledger = "mg_ledger_elements";
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() == DbProviderType.PostgreSql)
        {
            Assert.NotNull(db.PostgreSql());
            return;
        }

        Assert.Throws<NotSupportedException>(() => db.PostgreSql());
        await ResetMigrationTablesAsync(db, ledger, "mg_elements");
        var migrator = new DmMigrator(new DmMigrationOptions { TableStateTableName = ledger }).AddTable<ElementsModel>();
        var result = await migrator.MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Equal(
            ["enabled", "org", "app"],
            result.Tables[0].Reconciliation!.IgnoredProviderElements.Select(e => e.Name).OrderByDescending(n => n.Length)
        );
        Assert.Empty(result.Tables[0].Reconciliation!.ProviderElementChanges);

        var plan = await db.GetTableReconciliationPlanAsync<ElementsModel>(applySafeAlterations: true, applyDrops: true);
        Assert.False(plan.HasChanges);
        Assert.Equal(3, plan.IgnoredProviderElements.Count);
        Assert.Equal(3, (await db.ReconcileTableAsync<ElementsModel>()).IgnoredProviderElements.Count);
    }

    [DmTable(null, "mg_elements")]
    [DmPostgreSqlRowSecurity]
    [DmPostgreSqlPolicy("org", Using = "id > 0")]
    [DmPostgreSqlGrant("app", DmPostgreSqlTablePrivileges.Select)]
    public class ElementsModel
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }
}
