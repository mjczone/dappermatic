using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// A declared column goes with its index, unique constraint, check and foreign key; the rows and the other elements
    /// stay. An older version still running does not add the column again.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_drops_a_declared_column_and_what_uses_it_Async()
    {
        const string ledger = "mg_ledger_drop";
        using var db = await OpenConnectionAsync();
        await ResetMigrationTablesAsync(db, ledger, "mg_drop", "mg_drop_ref");

        var parent = MgTable("mg_drop_ref", MgId("mg_drop_ref"));
        DmTable V1() =>
            new(
                null,
                "mg_drop",
                [MgId("mg_drop"), MgText("mg_drop", "name"), MgInt("mg_drop", "ref_id"), MgInt("mg_drop", "legacy")],
                checkConstraints: [new DmCheckConstraint(null, "mg_drop", "legacy", "ck_mg_drop_legacy", "legacy > 0")],
                defaultConstraints: [new DmDefaultConstraint(null, "mg_drop", "legacy", "df_mg_drop_legacy", "7")],
                uniqueConstraints:
                [
                    new DmUniqueConstraint(null, "mg_drop", "uc_mg_drop", [new DmOrderedColumn("legacy"), new DmOrderedColumn("name")]),
                ],
                foreignKeyConstraints:
                [
                    new DmForeignKeyConstraint(
                        null,
                        "mg_drop",
                        "fk_mg_drop_ref",
                        [new DmOrderedColumn("ref_id")],
                        "mg_drop_ref",
                        [new DmOrderedColumn("id")]
                    ),
                ],
                indexes:
                [
                    new DmIndex(null, "mg_drop", "ix_mg_drop_legacy", [new DmOrderedColumn("legacy")]),
                    new DmIndex(null, "mg_drop", "ix_mg_drop_name", [new DmOrderedColumn("name")]),
                ]
            );
        DmTable V2()
        {
            var table = MgTable("mg_drop", MgId("mg_drop"), MgText("mg_drop", "name"));
            table.Indexes = [new DmIndex(null, "mg_drop", "ix_mg_drop_name", [new DmOrderedColumn("name")])];
            table.DroppedColumns = ["legacy", "REF_ID", "never_existed"];
            return table;
        }

        Assert.True((await Migrator(ledger, null, parent, V1()).MigrateAsync(db)).IsComplete);
        await db.ExecuteAsync("INSERT INTO mg_drop_ref (id) VALUES (1)");
        await db.ExecuteAsync("INSERT INTO mg_drop (id, name, ref_id, legacy) VALUES (1, 'kept', 1, 5)");

        // Not asked to apply drops, reconciliation only reports them.
        var reported = await db.ReconcileTableAsync(V2());
        Assert.False(reported.Changed);
        Assert.Equal(2, reported.Drift.Count(d => d.Description.Contains("declared as dropped", StringComparison.Ordinal)));

        var plan = await db.GetTableReconciliationPlanAsync(V2(), applyDrops: true);
        Assert.True(plan.HasChanges);
        Assert.Equal(["ref_id", "legacy"], plan.Drops.Where(d => d.ElementType == DmSchemaElementType.Column).Select(d => d.Name));
        Assert.Contains(plan.Drops, d => d.UsedColumn == "legacy" && d.Name == "ix_mg_drop_legacy");

        var off = new DmMigrator(new DmMigrationOptions { TableStateTableName = ledger + "_off", ApplyDrops = false }).AddTable(V2());
        Assert.Empty(Assert.Single((await off.MigrateAsync(db)).Tables).Reconciliation!.Dropped);
        Assert.True(await db.DoesColumnExistAsync(null, "mg_drop", "legacy"));
        await db.DropTableIfExistsAsync(null, ledger + "_off");

        var events = new List<DmMigrationEvent>();
        var result = await Migrator(ledger, events.Add, parent, V2()).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Pending.SelectMany(p => p.Reconciliation!.Blocked)));
        Assert.Contains(events, e => e.Message.Contains("dropped", StringComparison.Ordinal) && e.Message.Contains("'legacy'", StringComparison.Ordinal));

        var actual = (await db.GetTableAsync(null, "mg_drop"))!;
        Assert.Equal(["id", "name"], actual.Columns.Select(c => c.ColumnName));
        Assert.Equal("ix_mg_drop_name", Assert.Single(actual.Indexes).IndexName);
        Assert.Empty(actual.ForeignKeyConstraints);
        Assert.Empty(actual.UniqueConstraints);
        Assert.Empty(actual.CheckConstraints);
        Assert.Equal("kept", await db.ExecuteScalarAsync<string>("SELECT name FROM mg_drop WHERE id = 1"));

        Assert.All((await Migrator(ledger, null, parent, V2()).MigrateAsync(db)).Tables, t => Assert.Equal(DmTableMigrationOutcome.Unchanged, t.Outcome));

        var old = await Migrator(ledger, null, parent, V1()).MigrateAsync(db);
        Assert.Contains("dropped Column 'legacy'", Assert.Single(old.Superseded).State.SupersededBy);
        Assert.False(await db.DoesColumnExistAsync(null, "mg_drop", "legacy"));

        // Once every database is migrated the declarations can go, which leaves the model from before them. It has none of
        // the dropped names, so it is not mistaken for an older version.
        var bare = V2();
        bare.DroppedColumns = [];
        await ResetMigrationTablesAsync(db, ledger, "mg_drop", "mg_drop_ref");
        await Migrator(ledger, null, parent, V1()).MigrateAsync(db);
        await Migrator(ledger, null, parent, bare).MigrateAsync(db);
        await Migrator(ledger, null, parent, V2()).MigrateAsync(db);
        Assert.False(await db.DoesColumnExistAsync(null, "mg_drop", "legacy"));
        Assert.Empty((await Migrator(ledger, null, parent, bare).MigrateAsync(db)).Superseded);

        await ResetMigrationTablesAsync(db, ledger, "mg_drop", "mg_drop_ref");

        // On a new database the declarations do nothing.
        Assert.True((await Migrator(ledger, null, parent, V2()).MigrateAsync(db)).IsComplete);
        await ResetMigrationTablesAsync(db, ledger, "mg_drop", "mg_drop_ref");
    }

    /// <summary>
    /// A constraint or index under a new name takes the place of one declared as dropped, in one run, even where only one
    /// can exist, as with a SQL Server default.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_replaces_dropped_constraints_and_indexes_Async()
    {
        const string ledger = "mg_ledger_replace";
        using var db = await OpenConnectionAsync();
        await ResetMigrationTablesAsync(db, ledger, "mg_repl");

        DmTable Model(string suffix, string number) =>
            new(
                null,
                "mg_repl",
                [MgId("mg_repl"), MgInt("mg_repl", "age"), MgInt("mg_repl", "code")],
                checkConstraints: [new DmCheckConstraint(null, "mg_repl", "age", "ck_mg_repl" + suffix, $"age > {number}")],
                defaultConstraints: [new DmDefaultConstraint(null, "mg_repl", "age", "df_mg_repl" + suffix, number)],
                uniqueConstraints: [new DmUniqueConstraint(null, "mg_repl", "uc_mg_repl" + suffix, [new DmOrderedColumn("code")])],
                indexes: [new DmIndex(null, "mg_repl", "ix_mg_repl" + suffix, [new DmOrderedColumn("age"), new DmOrderedColumn("code")])]
            );

        await Migrator(ledger, null, Model("_1", "1")).MigrateAsync(db);
        var v2 = Model("_2", "22");
        v2.DroppedConstraints = ["ck_mg_repl_1", "df_mg_repl_1", "uc_mg_repl_1"];
        v2.DroppedIndexes = ["ix_mg_repl_1"];
        var result = await Migrator(ledger, null, v2).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.Pending.SelectMany(p => p.Reconciliation!.Blocked)));

        var actual = (await db.GetTableAsync(null, "mg_repl"))!;
        Assert.Equal("uc_mg_repl_2", Assert.Single(actual.UniqueConstraints).ConstraintName);
        // MySQL lists the unique constraint as an index too.
        Assert.Equal("ix_mg_repl_2", Assert.Single(actual.Indexes, i => !i.IsUnique).IndexName);

        // Only SQL Server stores a default's name. The others report a generated one.
        var namesDefaults = db.GetDbProviderType() == DbProviderType.SqlServer;
        var expected = 2 + (namesDefaults ? 1 : 0) + (await db.SupportsCheckConstraintsAsync() ? 1 : 0);
        Assert.Equal(expected, Assert.Single(result.Reconciled).Reconciliation!.Dropped.Count);
        Assert.Contains(namesDefaults ? "22" : "1", Assert.Single(actual.DefaultConstraints).Expression);
        if (await db.SupportsCheckConstraintsAsync())
        {
            var check = Assert.Single(actual.CheckConstraints);
            Assert.Equal("ck_mg_repl_2", check.ConstraintName);
            Assert.Contains("22", check.Expression);
        }

        var v3 = Model("_2", "22");
        v3.DefaultConstraints = [];
        v3.Columns[1].DefaultExpression = null;
        v3.DroppedConstraints = [namesDefaults ? "df_mg_repl_2" : "df_mg_repl_age"];
        Assert.True((await Migrator(ledger, null, v3).MigrateAsync(db)).IsComplete);
        Assert.Empty((await db.GetTableAsync(null, "mg_repl"))!.DefaultConstraints);

        await ResetMigrationTablesAsync(db, ledger, "mg_repl");
    }

    /// <summary>
    /// Whatever order things are declared in, one run drops them all: a column another table's dropped foreign key
    /// references, and tables that reference each other.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_drops_tables_and_referenced_columns_in_any_order_Async()
    {
        const string ledger = "mg_ledger_dropt";
        string[] tables = ["mg_dt_a", "mg_dt_b", "mg_dt_z", "mg_dt_x", "mg_dt_y"];
        using var db = await OpenConnectionAsync();
        await ResetMigrationTablesAsync(db, ledger, tables);

        static DmForeignKeyConstraint Fk(string table, string column, string to, string toColumn = "id") =>
            new(null, table, $"fk_{table}_{to}", [new DmOrderedColumn(column)], to, [new DmOrderedColumn(toColumn)]);

        DmTable A1()
        {
            var a = MgTable("mg_dt_a", MgId("mg_dt_a"), MgInt("mg_dt_a", "code"));
            a.UniqueConstraints = [new DmUniqueConstraint(null, "mg_dt_a", "uc_mg_dt_a", [new DmOrderedColumn("code")])];
            return a;
        }

        DmTable X() => MgTable("mg_dt_x", [MgId("mg_dt_x"), MgInt("mg_dt_x", "y_id", nullable: true)], Fk("mg_dt_x", "y_id", "mg_dt_y"));
        DmTable Y() => MgTable("mg_dt_y", [MgId("mg_dt_y"), MgInt("mg_dt_y", "x_id", nullable: true)], Fk("mg_dt_y", "x_id", "mg_dt_x"));
        var b1 = MgTable("mg_dt_b", [MgId("mg_dt_b"), MgInt("mg_dt_b", "a_code")], Fk("mg_dt_b", "a_code", "mg_dt_a", "code"));
        Assert.True((await Migrator(ledger, null, A1(), b1, X(), Y()).MigrateAsync(db)).IsComplete);

        var a2 = MgTable("mg_dt_a", MgId("mg_dt_a"));
        a2.DroppedColumns = ["code"];
        var b2 = MgTable("mg_dt_b", MgId("mg_dt_b"), MgInt("mg_dt_b", "a_code"));

        // While something still references them, neither the column nor the table is dropped, and nothing is lost.
        var early = await Migrator(ledger, null, a2, b2, X()).DropTable("mg_dt_y").MigrateAsync(db);
        Assert.False(early.IsComplete);
        Assert.Contains("fk_mg_dt_b_mg_dt_a", Assert.Single(Assert.Single(early.Pending).Reconciliation!.Blocked).Note);
        Assert.Contains("fk_mg_dt_x_mg_dt_y", Assert.Single(early.TableDrops).Blocked);
        Assert.True(await db.DoesTableExistAsync(null, "mg_dt_y"));
        Assert.True(await db.DoesUniqueConstraintExistAsync(null, "mg_dt_a", "uc_mg_dt_a"));

        // Two tables that both stay keep the foreign key between them.
        var outside = MgTable("mg_dt_z", [MgId("mg_dt_z"), MgInt("mg_dt_z", "x_id", nullable: true)], Fk("mg_dt_z", "x_id", "mg_dt_x"));
        var stuck = await Migrator(ledger, null, a2, b2, outside).DropTable("mg_dt_x").DropTable("mg_dt_y").MigrateAsync(db);
        Assert.All(stuck.TableDrops, d => Assert.NotNull(d.Blocked));
        Assert.Single((await db.GetTableAsync(null, "mg_dt_x"))!.ForeignKeyConstraints);
        Assert.Single((await db.GetTableAsync(null, "mg_dt_y"))!.ForeignKeyConstraints);
        await db.DropTableIfExistsAsync(null, "mg_dt_z");

        b2.DroppedConstraints = ["fk_mg_dt_b_mg_dt_a"];
        DmMigrator Current() => Migrator(ledger, null, a2, b2).DropTable("mg_dt_x").DropTable("mg_dt_y").DropTable("mg_dt_never");
        Assert.Equal(3, (await Current().GetPlanAsync(db)).TablesToDrop.Count);
        var result = await Current().MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("; ", result.TableDrops) + string.Join("; ", result.Pending.SelectMany(p => p.Reconciliation!.Blocked)));
        Assert.Equal([true, true, false], result.TableDrops.Select(d => d.Dropped));
        Assert.False(await db.DoesTableExistAsync(null, "mg_dt_x"));
        Assert.False(await db.DoesTableExistAsync(null, "mg_dt_y"));
        Assert.False(await db.DoesColumnExistAsync(null, "mg_dt_a", "code"));

        // Done once: the next run takes the fast path, and an older version does not create the tables again.
        Assert.False((await Current().GetPlanAsync(db)).HasChanges);
        Assert.False((await Current().MigrateAsync(db)).LockTaken);
        var old = await Migrator(ledger, null, X(), Y()).MigrateAsync(db);
        Assert.Equal(2, old.Superseded.Count);
        Assert.False(await db.DoesTableExistAsync(null, "mg_dt_x"));

        // A different table under the same name later is a new one, which the finished drop leaves alone.
        await db.CreateTableIfNotExistsAsync(MgTable("mg_dt_x", MgId("mg_dt_x")));
        await Current().MigrateAsync(db);
        await Current().MigrateAsync(db, force: true);
        Assert.True(await db.DoesTableExistAsync(null, "mg_dt_x"));

        await ResetMigrationTablesAsync(db, ledger, tables);
    }

    /// <summary>
    /// What the database refuses to drop is pending with everything it had, and views are never dropped along with a table.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_keeps_what_the_database_refuses_to_drop_Async()
    {
        const string ledger = "mg_ledger_dropr";
        using var db = await OpenConnectionAsync();
        var provider = db.GetDbProviderType();
        if (provider == DbProviderType.MySql)
        {
            // Nothing outside a table but a foreign key stops MySQL from dropping it or a column.
            return;
        }

        await db.ExecuteAsync("DROP VIEW IF EXISTS mg_dr_v");
        await db.ExecuteAsync("DROP VIEW IF EXISTS mg_dr_v2");
        await ResetMigrationTablesAsync(db, ledger, "mg_dr", "mg_dr2");

        var v1 = MgTable("mg_dr", MgId("mg_dr"), MgInt("mg_dr", "gone"), MgInt("mg_dr", "gone_too"));
        v1.Indexes = [new DmIndex(null, "mg_dr", "ix_mg_dr_gone", [new DmOrderedColumn("gone")])];
        await Migrator(ledger, null, v1, MgTable("mg_dr2", MgId("mg_dr2"))).MigrateAsync(db);

        await db.ExecuteAsync(
            provider switch
            {
                DbProviderType.SqlServer => "CREATE VIEW mg_dr_v WITH SCHEMABINDING AS SELECT id, gone FROM dbo.mg_dr",
                DbProviderType.Sqlite => "CREATE TRIGGER mg_dr_t AFTER INSERT ON mg_dr BEGIN UPDATE mg_dr SET gone = 1 WHERE id = NEW.id; END",
                _ => "CREATE VIEW mg_dr_v AS SELECT id, gone FROM mg_dr",
            }
        );
        if (provider != DbProviderType.Sqlite)
        {
            await db.ExecuteAsync(
                provider == DbProviderType.SqlServer
                    ? "CREATE VIEW mg_dr_v2 WITH SCHEMABINDING AS SELECT id FROM dbo.mg_dr2"
                    : "CREATE VIEW mg_dr_v2 AS SELECT id FROM mg_dr2"
            );
        }

        var v2 = MgTable("mg_dr", MgId("mg_dr"), MgInt("mg_dr", "added", nullable: true));
        v2.DroppedColumns = ["gone", "gone_too"];
        var migrator = Migrator(ledger, null, v2).DropTable("mg_dr2");
        var result = await migrator.MigrateAsync(db);

        Assert.Equal("gone", Assert.Single(Assert.Single(result.Pending).Reconciliation!.Blocked).Name);
        Assert.True(await db.DoesColumnExistAsync(null, "mg_dr", "gone"));
        Assert.True(await db.DoesIndexExistAsync(null, "mg_dr", "ix_mg_dr_gone"));
        Assert.False(await db.DoesColumnExistAsync(null, "mg_dr", "gone_too"));
        Assert.True(await db.DoesColumnExistAsync(null, "mg_dr", "added"));

        if (provider != DbProviderType.Sqlite)
        {
            Assert.NotNull(Assert.Single(result.TableDrops).Blocked);
            Assert.True(await db.DoesViewExistAsync(null, "mg_dr_v2"));
            Assert.True(await db.DoesTableExistAsync(null, "mg_dr2"));
            await db.ExecuteAsync("DROP VIEW mg_dr_v");
            await db.ExecuteAsync("DROP VIEW mg_dr_v2");
        }
        else
        {
            await db.ExecuteAsync("DROP TRIGGER mg_dr_t");
        }

        Assert.True((await migrator.MigrateAsync(db)).IsComplete);
        Assert.False(await db.DoesColumnExistAsync(null, "mg_dr", "gone"));
        Assert.False(await db.DoesTableExistAsync(null, "mg_dr2"));
        await ResetMigrationTablesAsync(db, ledger, "mg_dr", "mg_dr2");
    }

    /// <summary>
    /// A model that both has and drops an element is refused before anything changes, and a primary key or a check that
    /// other columns share is not dropped.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_refuses_contradictory_drops_Async()
    {
        const string ledger = "mg_ledger_dropc";
        using var db = await OpenConnectionAsync();
        await ResetMigrationTablesAsync(db, ledger, "mg_dc");

        async Task RefusedAsync(Action<DmTable> change, Action<DmMigrator>? drop = null)
        {
            var table = MgTable("mg_dc", MgId("mg_dc"), MgText("mg_dc", "name"));
            change(table);
            var migrator = Migrator(ledger, null, table);
            drop?.Invoke(migrator);
            await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(db));
            Assert.False(await db.DoesTableExistAsync(null, "mg_dc"));
        }

        await RefusedAsync(t => t.DroppedColumns = ["NAME"]);
        await RefusedAsync(t => t.DroppedColumns = [" "]);
        await RefusedAsync(t =>
        {
            t.Indexes = [new DmIndex(null, "mg_dc", "x_mg_dc", [new DmOrderedColumn("name")])];
            t.DroppedConstraints = ["x_mg_dc"];
        });
        await RefusedAsync(t =>
        {
            t.Columns[1].PreviousNames = ["old_name"];
            t.DroppedColumns = ["old_name"];
        });
        await RefusedAsync(_ => { }, m => m.DropTable("MG_DC"));
        await RefusedAsync(t => t.PreviousNames = ["mg_dc_old"], m => m.DropTable("mg_dc_old"));
        await RefusedAsync(_ => { }, m => m.DropTable(ledger));

        var v1 = MgTable("mg_dc", MgId("mg_dc"), MgInt("mg_dc", "low"), MgInt("mg_dc", "high"));
        v1.CheckConstraints = [new DmCheckConstraint(null, "mg_dc", null, "ck_mg_dc", "low < high")];
        await db.CreateTableIfNotExistsAsync(v1);
        var v2 = MgTable("mg_dc", MgInt("mg_dc", "high"));
        v2.DroppedColumns = ["id", "low"];
        var plan = await db.GetTableReconciliationPlanAsync(v2, applyDrops: true);
        Assert.Contains(plan.Blocked, b => b.Name == "id" && b.Note!.Contains("primary key", StringComparison.Ordinal));
        if (await db.SupportsCheckConstraintsAsync())
        {
            Assert.Contains(plan.Blocked, b => b.Name == "low" && b.Note!.Contains("ck_mg_dc", StringComparison.Ordinal));
            v2.DroppedConstraints = ["ck_mg_dc"];
            v2.DroppedColumns = ["low"];
            var result = await db.ReconcileTableAsync(v2, applyDrops: true);
            Assert.Empty(result.Blocked);
            Assert.False(await db.DoesColumnExistAsync(null, "mg_dc", "low"));
        }

        await ResetMigrationTablesAsync(db, ledger, "mg_dc");
    }

    /// <summary>
    /// A foreign key in another schema is not looked for beforehand, so the database has to refuse. PostgreSQL would drop
    /// it along with a unique index. A name after a cast's colons is a type, not a column.
    /// </summary>
    [Fact]
    protected virtual async Task Postgresql_keeps_a_foreign_key_in_another_schema_Async()
    {
        using var db = await OpenConnectionAsync();
        if (db.GetDbProviderType() != DbProviderType.PostgreSql)
        {
            return;
        }

        await db.ExecuteAsync(
            """
            DROP SCHEMA IF EXISTS mg_pg_1 CASCADE;
            DROP SCHEMA IF EXISTS mg_pg_2 CASCADE;
            CREATE SCHEMA mg_pg_1;
            CREATE SCHEMA mg_pg_2;
            CREATE TABLE mg_pg_1.t (id int PRIMARY KEY, code int, "text" int, kind varchar(9), CONSTRAINT ck_kind CHECK (kind <> 'code'));
            CREATE UNIQUE INDEX ux_code ON mg_pg_1.t (code);
            CREATE TABLE mg_pg_2.r (id int PRIMARY KEY, code int, CONSTRAINT fk_r FOREIGN KEY (code) REFERENCES mg_pg_1.t (code));
            """
        );

        var model = new DmTable("mg_pg_1", "t", [MgId("t"), new DmColumn("mg_pg_1", "t", "kind", typeof(string), length: 9)]);
        model.DroppedColumns = ["code", "text"];
        using (var tx = db.BeginTransaction())
        {
            var result = await db.ReconcileTableAsync(model, applyDrops: true, tx: tx);
            tx.Commit();
            Assert.Equal("code", Assert.Single(result.Blocked).Name);
            Assert.Equal("text", Assert.Single(result.Dropped).Name);
        }

        Assert.Single((await db.GetTableAsync("mg_pg_2", "r"))!.ForeignKeyConstraints);
        Assert.True(await db.DoesIndexExistAsync("mg_pg_1", "t", "ux_code"));

        // Without a transaction, what went before the refusal is reported.
        await db.ExecuteAsync("CREATE INDEX a_code ON mg_pg_1.t (code); CREATE VIEW mg_pg_2.v AS SELECT code FROM mg_pg_1.t; DROP TABLE mg_pg_2.r");
        var partly = await db.ReconcileTableAsync(model, applyDrops: true);
        Assert.Equal("code", Assert.Single(partly.Blocked).Name);
        Assert.Equal(["a_code", "ux_code"], partly.Dropped.Select(d => d.Name).Order());

        await db.ExecuteAsync("DROP SCHEMA mg_pg_2 CASCADE; DROP SCHEMA mg_pg_1 CASCADE");
    }

    /// <summary>
    /// A drop that names no schema is for the listed schemas, so that a table that moved to the shared schema can be
    /// dropped from the others.
    /// </summary>
    [Fact]
    protected virtual async Task Migrator_drops_a_table_from_every_listed_schema_Async()
    {
        using var db = await OpenConnectionAsync();
        if (!db.SupportsSchemas())
        {
            return;
        }

        const string ledger = "mg_ledger_drops";
        string[] schemas = ["mg_ds_1", "mg_ds_2", "mg_ds_other"];
        foreach (var schema in schemas)
        {
            await db.CreateSchemaIfNotExistsAsync(schema);
            await db.DropTableIfExistsAsync(schema, "mg_ds_gone");
            await db.DropTableIfExistsAsync(schema, "mg_ds_kept");
            await db.DropTableIfExistsAsync(schema, ledger);
            await db.CreateTableIfNotExistsAsync(new DmTable(schema, "mg_ds_gone", [MgId("mg_ds_gone")]));
        }

        var migrator = Migrator(ledger, null, MgTable("mg_ds_kept", MgId("mg_ds_kept"))).DropTable("mg_ds_gone");
        var result = await migrator.MigrateSchemasAsync(() => OpenConnectionAsync().GetAwaiter().GetResult(), schemas[..2]);
        Assert.All(result.Schemas, s => Assert.Null(s.Exception));
        Assert.False(await db.DoesTableExistAsync("mg_ds_1", "mg_ds_gone"));
        Assert.False(await db.DoesTableExistAsync("mg_ds_2", "mg_ds_gone"));
        Assert.True(await db.DoesTableExistAsync("mg_ds_other", "mg_ds_gone"));

        migrator.DropTable("mg_ds_other", "mg_ds_gone");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            migrator.MigrateSchemasAsync(() => OpenConnectionAsync().GetAwaiter().GetResult(), schemas[..2])
        );

        foreach (var schema in schemas)
        {
            await db.DropTableIfExistsAsync(schema, "mg_ds_gone");
            await db.DropTableIfExistsAsync(schema, "mg_ds_kept");
            await db.DropTableIfExistsAsync(schema, ledger);
            await db.DropSchemaIfExistsAsync(schema);
        }
    }

    [Fact]
    public void Dropped_attributes_are_read_into_the_model()
    {
        var table = DmTableFactory.GetTable(typeof(MgDroppedModel));
        Assert.Equal(["fax", "legacy_code"], table.DroppedColumns);
        Assert.Equal(["ck_old"], table.DroppedConstraints);
        Assert.Equal(["ix_old"], table.DroppedIndexes);
    }

    [DmTable(null, "mg_dropped_model")]
    [DmDroppedColumns("fax", "legacy_code")]
    [DmDroppedConstraints("ck_old")]
    [DmDroppedIndexes("ix_old")]
    private sealed class MgDroppedModel
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }
    }
}
