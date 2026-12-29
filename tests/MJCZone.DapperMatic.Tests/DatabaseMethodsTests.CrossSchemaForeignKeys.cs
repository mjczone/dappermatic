using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// Foreign keys to tables in other schemas.
/// </summary>
public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// The models are registered in the wrong order, and the schema of the orders has customers of its own, so a foreign
    /// key that loses its schema references the wrong table. A database without schemas ignores them all.
    /// </summary>
    [Fact]
    protected virtual async Task Foreign_keys_reference_tables_in_other_schemas_Async()
    {
        using var db = await OpenConnectionAsync();
        var schemas = db.SupportsSchemas();
        await DropCrossSchemaTablesAsync(db);

        var migrator = new DmMigrator(new DmMigrationOptions { TableStateTableName = "xs_ledger" })
            .AddTable<XsOrder>()
            .AddTable<XsCustomer>()
            .AddTable<XsRegion>();
        var first = await migrator.MigrateAsync(db);
        Assert.True(first.IsComplete);

        var orders = (await db.GetTableAsync("xs_a", "xs_orders"))!;
        DmForeignKeyConstraint On(DmTable table, string column) =>
            table.ForeignKeyConstraints.Single(fk => fk.SourceColumns.Single().ColumnName == column);
        Assert.Equal(schemas ? "xs_b" : null, On(orders, "customer_id").ReferencedSchemaName);
        Assert.Equal(DmForeignKeyAction.Cascade, On(orders, "customer_id").OnDelete);
        Assert.Equal(schemas ? "xs_b" : null, On(orders, "region_id").ReferencedSchemaName);
        Assert.Null(On(orders, "parent_id").ReferencedSchemaName);
        if (db.GetDbProviderType() != DbProviderType.Sqlite)
        {
            Assert.Equal(schemas ? "xs_b" : null, orders.Columns.Single(c => c.ColumnName == "customer_id").ReferencedSchemaName);
        }

        // Nothing is left to do, and nothing differs.
        foreach (var type in new[] { typeof(XsOrder), typeof(XsCustomer), typeof(XsRegion) })
        {
            var plan = await db.GetTableReconciliationPlanAsync(DmTableFactory.GetTable(type));
            Assert.False(plan.HasChanges);
            Assert.Empty(plan.Drift);
        }

        // One by one: a constraint and a column.
        await db.CreateTableIfNotExistsAsync(new DmTable("xs_a", "xs_notes", [new DmColumn("xs_a", "xs_notes", "customer_id", typeof(int))]));
        Assert.True(
            await db.CreateForeignKeyConstraintIfNotExistsAsync(
                "xs_a", "xs_notes", "fk_xs_notes_customer", [new("customer_id")], "xs_customers", [new("id")], referencedSchemaName: "xs_b"
            )
        );
        Assert.True(
            await db.CreateColumnIfNotExistsAsync(
                "xs_a", "xs_notes", "region_id", typeof(int), isForeignKey: true, referencedTableName: "xs_regions", referencedColumnName: "id",
                referencedSchemaName: "xs_b"
            )
        );
        var notes = (await db.GetTableAsync("xs_a", "xs_notes"))!;
        Assert.Equal(2, notes.ForeignKeyConstraints.Count);
        Assert.All(notes.ForeignKeyConstraints, fk => Assert.Equal(schemas ? "xs_b" : null, fk.ReferencedSchemaName));

        // Several tables at once, with the foreign key only on the column.
        await db.DropTableIfExistsAsync("xs_a", "xs_notes");
        var column = new DmColumn("xs_a", "xs_notes", "customer_id", typeof(int))
        {
            IsForeignKey = true,
            ReferencedSchemaName = "xs_b",
            ReferencedTableName = "xs_customers",
            ReferencedColumnName = "id",
            OnDelete = DmForeignKeyAction.Cascade,
        };
        await db.CreateTablesIfNotExistsAsync([new DmTable("xs_a", "xs_notes", [column])]);
        var created = Assert.Single((await db.GetTableAsync("xs_a", "xs_notes"))!.ForeignKeyConstraints);
        Assert.Equal(schemas ? "xs_b" : null, created.ReferencedSchemaName);
        Assert.Equal(DmForeignKeyAction.Cascade, created.OnDelete);
        await db.DropTableIfExistsAsync("xs_a", "xs_notes");

        if (schemas)
        {
            // Another table of the same name is another table: dropping it is not stopped, and referencing it is drift.
            await db.CreateTableIfNotExistsAsync(
                new DmTable("xs_a", "xs_customers", [new DmColumn("xs_a", "xs_customers", "id", typeof(int), isPrimaryKey: true)])
            );
            var elsewhere = new DmTable("xs_a", "xs_orders", [new DmColumn("xs_a", "xs_orders", "customer_id", typeof(int))])
            {
                ForeignKeyConstraints =
                [
                    new DmForeignKeyConstraint(
                        "xs_a", "xs_orders", On(orders, "customer_id").ConstraintName, [new("customer_id")], "xs_customers", [new("id")],
                        DmForeignKeyAction.Cascade
                    ),
                ],
            };
            var plan = await db.GetTableReconciliationPlanAsync(elsewhere, DmReconcileElements.ForeignKeyConstraints);
            Assert.Contains(
                plan.Drift,
                d => d.ElementType == DmSchemaElementType.ForeignKeyConstraint && d.Actual!.Contains("xs_b.xs_customers", StringComparison.Ordinal)
            );

            var drops = await new DmMigrator(new DmMigrationOptions { TableStateTableName = "xs_ledger" })
                .DropTable("xs_a", "xs_customers")
                .DropTable("xs_b", "xs_customers")
                .MigrateAsync(db);
            Assert.True(drops.TableDrops.Single(d => d.TableKey == "xs_a.xs_customers").Dropped);
            Assert.Contains("'xs_a.xs_orders'", drops.TableDrops.Single(d => d.TableKey == "xs_b.xs_customers").Blocked, StringComparison.Ordinal);

            // Tables that reference each other across schemas go together, and nothing else stops them.
            var all = await new DmMigrator(new DmMigrationOptions { TableStateTableName = "xs_ledger" })
                .DropTable("xs_b", "xs_regions")
                .DropTable("xs_b", "xs_customers")
                .DropTable("xs_a", "xs_orders")
                .MigrateAsync(db);
            Assert.All(all.TableDrops, d => Assert.True(d.Dropped, d.Blocked));
        }

        await DropCrossSchemaTablesAsync(db);
    }

    /// <summary>
    /// MySQL has no schemas, but its foreign keys can reference another database, and MySQL cannot rename one: it is
    /// dropped and added again, which must not point it at this database's table of the same name.
    /// </summary>
    [Fact]
    protected virtual async Task Mysql_foreign_keys_to_another_database_keep_it_when_renamed_Async()
    {
        using var admin = await OpenServerAdminConnectionAsync();
        if (admin is null)
        {
            return;
        }

        using var db = await OpenConnectionAsync();
        var database = await db.ExecuteScalarAsync<string>("SELECT DATABASE()");
        const string other = "dm_xs_other";
        await admin.ExecuteAsync($"DROP TABLE IF EXISTS `{database}`.xs_child");
        await admin.ExecuteAsync($"DROP TABLE IF EXISTS `{database}`.xs_parent");
        await admin.ExecuteAsync($"DROP DATABASE IF EXISTS {other}");
        await admin.ExecuteAsync($"CREATE DATABASE {other}");
        var user = (await db.ExecuteScalarAsync<string>("SELECT CURRENT_USER()"))!.Split('@');
        await admin.ExecuteAsync($"GRANT SELECT, REFERENCES ON {other}.* TO '{user[0]}'@'{user[1]}'");
        await admin.ExecuteAsync($"CREATE TABLE {other}.xs_parent (id int NOT NULL PRIMARY KEY)");
        await admin.ExecuteAsync($"CREATE TABLE `{database}`.xs_parent (id int NOT NULL PRIMARY KEY)");
        await admin.ExecuteAsync(
            $"CREATE TABLE `{database}`.xs_child (id int NOT NULL PRIMARY KEY, CONSTRAINT fk_xs_old FOREIGN KEY (id) REFERENCES {other}.xs_parent (id))"
        );

        Assert.True(await db.RenameForeignKeyConstraintIfExistsAsync(null, "xs_child", "fk_xs_old", "fk_xs_new"));
        var fk = Assert.Single((await db.GetTableAsync(null, "xs_child"))!.ForeignKeyConstraints);
        Assert.Equal("fk_xs_new", fk.ConstraintName);
        Assert.Equal(other, fk.ReferencedSchemaName);

        // A model that names the other database matches; one that does not is about this database's table.
        async Task<List<DmSchemaDrift>> DriftAsync(string? referencedSchemaName)
        {
            var model = new DmTable(null, "xs_child", [new DmColumn(null, "xs_child", "id", typeof(int), isPrimaryKey: true)])
            {
                ForeignKeyConstraints =
                [
                    new DmForeignKeyConstraint(null, "xs_child", "fk_xs_new", [new("id")], "xs_parent", [new("id")], referencedSchemaName: referencedSchemaName),
                ],
            };
            var plan = await db.GetTableReconciliationPlanAsync(model, DmReconcileElements.ForeignKeyConstraints);
            Assert.Empty(plan.MissingForeignKeyConstraints);
            return [.. plan.Drift.Where(d => d.ElementType == DmSchemaElementType.ForeignKeyConstraint)];
        }

        Assert.Empty(await DriftAsync(other));
        Assert.Single(await DriftAsync(null));

        // The other database's table is not this one, so this one can be dropped.
        var drops = await new DmMigrator(new DmMigrationOptions { TableStateTableName = "xs_ledger" }).DropTable("xs_parent").MigrateAsync(db);
        Assert.True(Assert.Single(drops.TableDrops).Dropped);

        await db.DropTableIfExistsAsync(null, "xs_child");
        await db.DropTableIfExistsAsync(null, "xs_ledger");
        await admin.ExecuteAsync($"DROP DATABASE {other}");
    }

    private static async Task DropCrossSchemaTablesAsync(System.Data.IDbConnection db)
    {
        foreach (var (schema, table) in new[] { ("xs_a", "xs_notes"), ("xs_a", "xs_orders"), ("xs_a", "xs_customers"), ("xs_b", "xs_customers"), ("xs_b", "xs_regions") })
        {
            await db.DropTableIfExistsAsync(schema, table);
        }

        await db.DropTableIfExistsAsync(null, "xs_ledger");
        if (db.SupportsSchemas())
        {
            await db.DropSchemaIfExistsAsync("xs_a");
            await db.DropSchemaIfExistsAsync("xs_b");
        }
    }

    [DmTable("xs_a", "xs_orders")]
    [DmForeignKeyConstraint(new[] { "parent_id" }, typeof(XsOrder), referencedColumnNames: new[] { "id" })]
    public class XsOrder
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("parent_id", isNullable: true)]
        public int? ParentId { get; set; }

        // The schema comes from the referenced model.
        [DmColumn("customer_id")]
        [DmForeignKeyConstraint(referencedType: typeof(XsCustomer), referencedColumnNames: new[] { "id" }, onDelete: DmForeignKeyAction.Cascade)]
        public int CustomerId { get; set; }

        // Declared on the column only, by name.
        [DmColumn("region_id", isForeignKey: true, referencedTableName: "xs_regions", referencedColumnName: "id", referencedSchemaName: "xs_b")]
        public int RegionId { get; set; }
    }

    [DmTable("xs_b", "xs_customers")]
    public class XsCustomer
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }

    [DmTable("xs_b", "xs_regions")]
    public class XsRegion
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }

    [DmTable(tableName: "xs_plain")]
    public class XsPlain
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }

    [DmTable("xs_a", "xs_mixed")]
    public class XsMixed
    {
        [DmColumn("plain_id")]
        [DmForeignKeyConstraint(referencedType: typeof(XsPlain), referencedColumnNames: new[] { "id" })]
        public int PlainId { get; set; }

        [DmColumn("other_id")]
        [DmForeignKeyConstraint(referencedType: typeof(XsPlain), referencedColumnNames: new[] { "id" }, referencedSchemaName: "xs_c")]
        public int OtherId { get; set; }
    }

    /// <summary>
    /// A referenced model without a schema is in the default one, and a schema stated on the attribute wins.
    /// </summary>
    [Fact]
    public void Referenced_type_decides_the_referenced_schema()
    {
        var mixed = DmTableFactory.GetTable(typeof(XsMixed)).ForeignKeyConstraints;
        Assert.Equal(string.Empty, mixed.Single(fk => fk.SourceColumns[0].ColumnName == "plain_id").ReferencedSchemaName);
        Assert.Equal("xs_c", mixed.Single(fk => fk.SourceColumns[0].ColumnName == "other_id").ReferencedSchemaName);
        Assert.Null(DmTableFactory.GetTable(typeof(XsOrder)).ForeignKeyConstraints.Single(fk => fk.SourceColumns[0].ColumnName == "parent_id").ReferencedSchemaName);
    }
}
