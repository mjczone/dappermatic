using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    protected static DmTable OptionsTable(params DmProviderElement[] elements) =>
        new(
            null,
            "tg_all",
            [
                new DmColumn(null, "tg_all", "id", typeof(int), isPrimaryKey: true),
                new DmColumn(null, "tg_all", "name", typeof(string), length: 50, isNullable: true),
                new DmColumn(null, "tg_all", "kind", typeof(string), length: 20, isNullable: true),
            ]
        )
        {
            ProviderElements = [.. elements],
        };

    protected static async Task CreateOptionsTableAsync(IDbConnection db, params DmProviderTrigger[] triggers)
    {
        await ResetTriggerTablesAsync(db);
        await db.DropTableIfExistsAsync(null, "tg_all");
        Assert.True(await db.CreateTableIfNotExistsAsync(OptionsTable(triggers)));
        await AssertCreatesTheSameAgainAsync(db, null, "tg_all");
        var plan = await db.GetTableReconciliationPlanAsync(OptionsTable(triggers), applySafeAlterations: true);
        Assert.False(plan.HasChanges, string.Join("; ", plan.ProviderElementChanges));
        Assert.Empty(plan.Drift);
    }
}
