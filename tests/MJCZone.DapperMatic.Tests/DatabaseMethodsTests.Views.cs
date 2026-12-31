using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("my_app")]
    protected virtual async Task Can_perform_simple_crud_on_views_Async(string? schemaName)
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, schemaName);

        var supportsSchemas = db.SupportsSchemas();

        var tableForView = "testTableForView";

        var schemaQualifiedTableName = db.GetSchemaQualifiedTableName(schemaName, tableForView);

        await db.CreateTableIfNotExistsAsync(
            schemaName,
            tableForView,
            [
                new DmColumn(schemaName, tableForView, "id", typeof(int), isPrimaryKey: true, isAutoIncrement: true),
                new DmColumn(schemaName, tableForView, "name", typeof(string)),
            ]
        );

        var viewName = "testView";
        var definition = $"SELECT * FROM {schemaQualifiedTableName}";
        var created = await db.CreateViewIfNotExistsAsync(schemaName, viewName, definition);
        Assert.True(created);

        var createdAgain = await db.CreateViewIfNotExistsAsync(schemaName, viewName, definition);
        Assert.False(createdAgain);

        var exists = await db.DoesViewExistAsync(schemaName, viewName);
        Assert.True(exists);

        var view = await db.GetViewAsync(schemaName, viewName);
        Assert.NotNull(view);

        var viewNames = await db.GetViewNamesAsync(schemaName);
        Assert.Contains(viewName, viewNames, StringComparer.OrdinalIgnoreCase);

        await db.ExecuteAsync($"INSERT INTO {schemaQualifiedTableName} (name) VALUES ('test123')");
        await db.ExecuteAsync($"INSERT INTO {schemaQualifiedTableName} (name) VALUES ('test456')");
        var tableRowCount = await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {schemaQualifiedTableName}");
        var viewRowCount = await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {schemaQualifiedTableName}");

        Assert.Equal(2, tableRowCount);
        Assert.Equal(2, viewRowCount);

        var updatedName = viewName + "blahblahblah";
        var updatedDefinition = $"SELECT * FROM {schemaQualifiedTableName} WHERE id = 1";
        var updated = await db.UpdateViewIfExistsAsync(schemaName, updatedName, updatedDefinition);
        Assert.False(updated); // view doesn't exist

        var renamed = await db.RenameViewIfExistsAsync(schemaName, viewName, updatedName);
        Assert.True(renamed);

        var renamedView = await db.GetViewAsync(schemaName, updatedName);
        Assert.NotNull(renamedView);
        Assert.Equal(view.Definition, renamedView.Definition);

        updated = await db.UpdateViewIfExistsAsync(schemaName, updatedName, updatedDefinition);
        Assert.True(updated);

        var updatedView = await db.GetViewAsync(schemaName, updatedName);
        Assert.NotNull(updatedView);
        Assert.Contains("= 1", updatedView.Definition, StringComparison.OrdinalIgnoreCase);

        // databases often rewrite the definition, so we just check that it contains the updated definition
        Assert.StartsWith("select ", updatedView.Definition.Trim(), StringComparison.OrdinalIgnoreCase);

        var dropped = await db.DropViewIfExistsAsync(schemaName, viewName);
        Assert.False(dropped);
        dropped = await db.DropViewIfExistsAsync(schemaName, updatedName);
        Assert.True(dropped);

        exists = await db.DoesViewExistAsync(schemaName, viewName);
        Assert.False(exists);
        exists = await db.DoesViewExistAsync(schemaName, updatedName);
        Assert.False(exists);

        await db.DropTableIfExistsAsync(schemaName, tableForView);
    }

    [Fact]
    protected virtual async Task A_view_can_be_declared_on_a_class_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropViewIfExistsAsync<LargeOrderView>();
        await db.DropTableIfExistsAsync<ViewedOrder>();
        await db.CreateTableIfNotExistsAsync<ViewedOrder>();
        await db.ExecuteAsync("INSERT INTO viewed_orders (id, total) VALUES (1, 50), (2, 500)");

        Assert.False(await db.UpdateViewIfExistsAsync<LargeOrderView>());
        Assert.True(await db.CreateViewIfNotExistsAsync<LargeOrderView>());
        Assert.False(await db.CreateViewIfNotExistsAsync<LargeOrderView>());
        Assert.True(await db.DoesViewExistAsync<LargeOrderView>());
        Assert.NotNull(await db.GetViewAsync<LargeOrderView>());
        Assert.Equal(2, (await db.QueryAsync<LargeOrderView>("SELECT id FROM large_orders")).Single().Id);
        Assert.True(await db.UpdateViewIfExistsAsync<LargeOrderView>());

        Assert.True(await db.RenameViewIfExistsAsync<LargeOrderView>("big_orders"));
        Assert.False(await db.DoesViewExistAsync<LargeOrderView>());
        Assert.True(await db.RenameViewIfExistsAsync(null, "big_orders", "large_orders"));
        Assert.True(await db.DropViewIfExistsAsync<LargeOrderView>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.CreateViewIfNotExistsAsync<ViewedOrder>());
        await db.DropTableIfExistsAsync<ViewedOrder>();
    }

    [Fact]
    protected virtual async Task A_view_can_differ_per_database_Async()
    {
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        await db.DropViewIfExistsAsync(null, "provider_view");

        var view = new DmView(null, "provider_view", p => $"SELECT '{p}' AS name");
        Assert.True(await db.CreateViewIfNotExistsAsync(view));
        Assert.Equal(provider.ToString(), await db.ExecuteScalarAsync<string>("SELECT name FROM provider_view"));

        view.DefinitionFunc = p => $"SELECT 'other {p}' AS name";
        Assert.True(await db.UpdateViewIfExistsAsync(view));
        Assert.Equal($"other {provider}", await db.ExecuteScalarAsync<string>("SELECT name FROM provider_view"));
        await db.DropViewIfExistsAsync(null, "provider_view");
    }

    [Fact]
    protected virtual async Task A_refused_change_leaves_a_view_as_it_was_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropViewIfExistsAsync(null, "kept_view");
        await db.DropViewIfExistsAsync(null, "taken_view");
        await db.CreateViewIfNotExistsAsync(null, "kept_view", "SELECT 1 AS n");
        await db.CreateViewIfNotExistsAsync(null, "taken_view", "SELECT 2 AS n");

        // The first is refused by DapperMatic, the others by the database. SQLite looks at tables only when a view is read.
        await Assert.ThrowsAnyAsync<Exception>(() => db.UpdateViewIfExistsAsync(null, "kept_view", "DROP TABLE x"));
        await Assert.ThrowsAnyAsync<Exception>(() => db.UpdateViewIfExistsAsync(null, "kept_view", "SELECT FROM WHERE"));
        await Assert.ThrowsAnyAsync<Exception>(() => db.RenameViewIfExistsAsync(null, "kept_view", "taken_view"));

        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT n FROM kept_view"));
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT n FROM taken_view"));
        await db.DropViewIfExistsAsync(null, "kept_view");
        await db.DropViewIfExistsAsync(null, "taken_view");
    }

    [DmTable(tableName: "viewed_orders")]
    private sealed class ViewedOrder
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("total")]
        public int Total { get; set; }
    }

    [DmView("SELECT id, total FROM {schema}.viewed_orders WHERE total > 100", viewName: "large_orders")]
    private sealed class LargeOrderView
    {
        [DmColumn("id")]
        public int Id { get; set; }

        [DmColumn("total")]
        public int Total { get; set; }
    }

    [Fact]
    protected virtual async Task An_underscore_in_the_name_of_a_view_stands_only_for_itself_Async()
    {
        using var db = await OpenConnectionAsync();
        foreach (var name in new[] { "report_1", "reportx1", "us_ledger" })
        {
            await db.DropViewIfExistsAsync(null, name);
        }

        await db.DropTableIfExistsAsync(null, "us_ledger");
        await db.CreateViewIfNotExistsAsync(null, "reportx1", "SELECT 1 AS n");
        Assert.False(await db.DoesViewExistAsync(null, "report_1"));
        Assert.Null(await db.GetViewAsync(null, "report_1"));
        Assert.Empty(await db.GetViewNamesAsync(null, "report_1"));
        Assert.False(await db.UpdateViewIfExistsAsync(null, "report_1", "SELECT 2 AS n"));
        var options = new Migrations.DmMigrationOptions { TableStateTableName = "us_ledger" };
        Assert.False((await new Migrations.DmMigrator(options).DropView("report_1").MigrateAsync(db)).ObjectDrops.Single().Dropped);

        Assert.True(await db.CreateViewIfNotExistsAsync(null, "report_1", "SELECT 3 AS n"));
        Assert.Equal("report_1", (await db.GetViewAsync(null, "report_1"))!.ViewName);
        Assert.Equal(["report_1", "reportx1"], (await db.GetViewNamesAsync(null, "report*")).Order(StringComparer.Ordinal));
        Assert.Equal(2, (await db.GetViewNamesAsync(null, "report?1")).Count);
        Assert.Empty(await db.GetViewNamesAsync(null, "report?"));
        Assert.True(await db.DropViewIfExistsAsync(null, "report_1"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT n FROM reportx1"));
        await db.DropViewIfExistsAsync(null, "reportx1");
        await db.DropTableIfExistsAsync(null, "us_ledger");
    }
}
