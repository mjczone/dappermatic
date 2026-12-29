using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    private static readonly string[] IxDisplayName = ["display_name"];

    private static DmTable IxTable(params DmIndex[] indexes)
    {
        var table = new DmTable(
            null,
            "ix_users",
            [
                new DmColumn("id", typeof(int)) { IsNullable = false },
                new DmColumn("tenant_id", typeof(int)) { IsNullable = true },
                new DmColumn("email", typeof(string), length: 100) { IsNullable = true },
                new DmColumn("display_name", typeof(string), length: 100) { IsNullable = true },
                new DmColumn("status", typeof(string), length: 20) { IsNullable = true },
                new DmColumn("deleted_at", typeof(DateTime)) { IsNullable = true },
            ]
        )
        {
            Indexes = [.. indexes],
        };
        foreach (var index in indexes)
        {
            index.TableName = table.TableName;
        }

        return table;
    }

    private static DmIndex IxExpression() =>
        new(
            "ix_users_lower",
            [new("tenant_id", DmColumnOrder.Descending), DmOrderedColumn.FromExpression("LOWER(email)")]
        );

    private static DmIndex IxCondition(
        bool isUnique = false,
        string condition = "tenant_id > 5 AND status = 'it''s (a, b)'"
    ) => new("ix_users_condition", [new("email")], isUnique) { Condition = condition };

    private static DmIndex IxIncluded(params string[] columns) =>
        new("ix_users_included", [new("tenant_id")]) { IncludedColumns = [.. columns] };

    [Fact]
    protected virtual async Task Index_features_are_created_and_read_back_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        var model = IxTable(IxExpression(), IxCondition(), IxIncluded("display_name", "status"));

        var created = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.True(created.TableCreated);

        var table = (await db.GetTableAsync(null, "ix_users"))!;
        var single = await db.GetIndexesAsync(null, "ix_users");
        Assert.Equal(
            table.Indexes.OrderBy(i => i.IndexName).Select(i => $"{i.IndexName} {i}"),
            single.OrderBy(i => i.IndexName).Select(i => $"{i.IndexName} {i}")
        );
        var expression = table.Indexes.Find(i => i.IndexName == "ix_users_lower");
        var condition = table.Indexes.Find(i => i.IndexName == "ix_users_condition")!;
        var included = table.Indexes.Find(i => i.IndexName == "ix_users_included")!;

        if (await db.SupportsIndexExpressionsAsync())
        {
            Assert.Equal(2, expression!.Columns.Count);
            Assert.Equal(DmColumnOrder.Descending, expression.Columns[0].Order);
            Assert.Contains("lower", expression.Columns[1].Expression!, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Null(expression);
            Assert.Contains(created.Blocked, b => b.Name == "ix_users_lower" && b.Unsupported);
        }

        Assert.Equal(await db.SupportsIndexConditionsAsync(), condition.Condition is not null);
        Assert.Equal(
            await db.SupportsIndexConditionsAsync(),
            !created.ReducedIndexes.Any(i => i.Name == "ix_users_condition")
        );
        Assert.Equal(
            await db.SupportsIncludedColumnsAsync() ? ["display_name", "status"] : [],
            included.IncludedColumns
        );
        Assert.Equal("tenant_id", Assert.Single(included.Columns).ColumnName);
        Assert.False(table.Columns.Find(c => c.ColumnName == "email")!.IsUnique);

        // Whatever this reports or changes would be a false difference, because the table is the model
        foreach (var useTransaction in new[] { false, true })
        {
            using var tx = useTransaction ? db.BeginTransaction() : null;
            var again = await db.ReconcileTableAsync(model, replaceIndexes: true, tx: tx);
            Assert.False(again.Changed, string.Join("; ", again.ReplacedIndexes));
            Assert.Empty(again.Drift);
            Assert.All(again.Blocked, b => Assert.True(b.Unsupported));
            tx?.Commit();
        }

        // What was read back creates the same indexes again
        Assert.True(await db.DropTableIfExistsAsync(null, "ix_users"));
        Assert.True(await db.CreateTableIfNotExistsAsync(table));
        Assert.Equal(
            table.Indexes.OrderBy(i => i.IndexName).Select(i => i.ToString()),
            (await db.GetIndexesAsync(null, "ix_users")).OrderBy(i => i.IndexName).Select(i => i.ToString())
        );
    }

    [Fact]
    protected virtual async Task Create_and_alter_index_methods_take_the_features_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.CreateTableIfNotExistsAsync(IxTable());
        await db.ExecuteAsync(
            "INSERT INTO ix_users (id, tenant_id, email) VALUES (1, 1, 'a'), (2, 6, 'a'), (3, 7, 'b')"
        );
        var conditions = await db.SupportsIndexConditionsAsync();

        // Two rows have the same email, but only one of them meets the condition
        Assert.Equal(
            conditions,
            await db.CreateIndexIfNotExistsAsync(
                null,
                "ix_users",
                "ix_users_email",
                [new("email")],
                isUnique: true,
                includedColumns: IxDisplayName,
                condition: "(tenant_id > 5)"
            )
        );
        Assert.Equal(conditions, await db.DoesIndexExistAsync(null, "ix_users", "ix_users_email"));

        // Replacing it by one that the rows do not allow leaves the old one
        await db.DropIndexIfExistsAsync(null, "ix_users", "ix_users_email");
        Assert.False(await db.AlterIndexIfExistsAsync(null, "ix_users", "ix_users_email", [new("email")]));
        Assert.True(await db.CreateIndexIfNotExistsAsync(null, "ix_users", "ix_users_email", [new("email")]));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.AlterIndexIfExistsAsync(null, "ix_users", "ix_users_email", [new("email")], isUnique: true)
        );
        Assert.False((await db.GetIndexAsync(null, "ix_users", "ix_users_email"))!.IsUnique);

        Assert.True(
            await db.AlterIndexIfExistsAsync(null, "ix_users", "ix_users_email", [new("id"), new("email")], true)
        );
        Assert.Equal("unique (id, email)", (await db.GetIndexAsync(null, "ix_users", "ix_users_email"))!.ToString());

        // Also without the method that marks an expression
        Assert.Equal(
            await db.SupportsIndexExpressionsAsync(),
            await db.CreateIndexIfNotExistsAsync(null, "ix_users", "ix_users_upper", [new("upper(email)")])
        );
    }

    [Fact]
    protected virtual async Task Migrator_replaces_an_index_that_changed_in_the_model_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.DropTableIfExistsAsync(null, "ix_ledger");
        var log = new List<string>();
        DmMigrator Migrator(DmTable model, bool replace = true) =>
            new DmMigrator(
                new DmMigrationOptions
                {
                    TableStateTableName = "ix_ledger",
                    ReplaceIndexes = replace,
                    Log = e => log.Add(e.Message),
                }
            ).AddTable(model);

        var first = IxTable(new DmIndex("ix_users_condition", [new("email")]));
        await Migrator(first).MigrateAsync(db);
        await db.ExecuteAsync("INSERT INTO ix_users (id, tenant_id, email) VALUES (1, 1, 'a'), (2, 6, 'a')");

        // Off: reported only
        var second = IxTable(new DmIndex("ix_users_condition", [new("email"), new("id")]));
        var off = Assert.Single((await Migrator(second, replace: false).MigrateAsync(db)).Tables).Reconciliation!;
        Assert.Contains(off.Drift, d => d.Name == "ix_users_condition");
        Assert.Empty(off.ReplacedIndexes);

        // On, with a condition that is new in the model
        var third = IxTable(IxCondition(condition: "tenant_id > 5"));
        var on = Assert.Single((await Migrator(third).MigrateAsync(db, force: true)).Tables).Reconciliation!;
        var stored = (await db.GetIndexAsync(null, "ix_users", "ix_users_condition"))!;
        if (await db.SupportsIndexConditionsAsync())
        {
            Assert.Equal("ix_users_condition", Assert.Single(on.ReplacedIndexes).Index.IndexName);
            Assert.NotNull(stored.Condition);

            // An instance of the earlier version does not put the old index back
            var old = Assert.Single((await Migrator(second).MigrateAsync(db)).Tables);
            Assert.Equal(DmTableMigrationOutcome.Superseded, old.Outcome);

            // Another condition
            var fourth = IxTable(IxCondition(condition: "tenant_id > 6"));
            Assert.Single(
                Assert.Single((await Migrator(fourth).MigrateAsync(db)).Tables).Reconciliation!.ReplacedIndexes
            );
            Assert.Contains("6", (await db.GetIndexAsync(null, "ix_users", "ix_users_condition"))!.Condition!);
        }
        else
        {
            Assert.Null(stored.Condition);
            Assert.Contains(log, m => m.Contains("ix_users_condition") && m.Contains("without its condition"));

            log.Clear();
            var unique = IxTable(IxCondition(isUnique: true));
            var result = await Migrator(unique).MigrateAsync(db);
            Assert.True(result.IsComplete);
            Assert.Contains(log, m => m.Contains("was not created") && m.Contains("refuse valid rows"));
        }

        // Two rows have the same email, so the unique index is refused, and the old one stays
        var refused = await Migrator(IxTable(new DmIndex("ix_users_condition", [new("email")], true))).MigrateAsync(db);
        Assert.False(refused.IsComplete);
        Assert.False((await db.GetIndexAsync(null, "ix_users", "ix_users_condition"))!.IsUnique);
        await db.DropTableIfExistsAsync(null, "ix_ledger");
    }

    [Fact]
    protected virtual async Task An_index_follows_changes_to_the_columns_it_uses_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.CreateTableIfNotExistsAsync(IxTable(IxExpression(), IxCondition(), IxIncluded("display_name")));

        // A new column, and an index that starts to use it in the same run
        var model = IxTable(
            IxExpression(),
            IxCondition(condition: "is_active = 1"),
            IxIncluded("display_name", "is_active")
        );
        model.Columns.Add(new DmColumn("is_active", typeof(int)) { TableName = "ix_users", IsNullable = true });
        var added = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.DoesNotContain(added.Blocked, b => !b.Unsupported);
        Assert.Equal(
            await db.SupportsIndexConditionsAsync(),
            added.ReplacedIndexes.Any(r => r.Index.IndexName == "ix_users_condition")
        );
        Assert.Equal(
            await db.SupportsIncludedColumnsAsync(),
            added.ReplacedIndexes.Any(r => r.Index.IndexName == "ix_users_included")
        );

        // A dropped column takes the indexes that use it along, in whichever part
        model = IxTable(IxExpression());
        model.DroppedColumns = ["is_active"];
        var dropped = await db.ReconcileTableAsync(model, applyDrops: true, replaceIndexes: true);
        Assert.Empty(dropped.Blocked.Where(b => !b.Unsupported));
        Assert.False(await db.DoesColumnExistAsync(null, "ix_users", "is_active"));
        Assert.Equal(
            !await db.SupportsIndexConditionsAsync(),
            await db.DoesIndexExistAsync(null, "ix_users", "ix_users_condition")
        );

        // The method does the same, where it does not have to recreate the table
        if (db.GetDbProviderType() != DbProviderType.Sqlite)
        {
            await db.CreateIndexIfNotExistsAsync(
                null,
                "ix_users",
                "ix_users_s",
                [new("id")],
                includedColumns: ["status"],
                condition: "status = 'a'"
            );
            Assert.True(await db.DropColumnIfExistsAsync(null, "ix_users", "status"));
            Assert.True(await db.DropColumnIfExistsAsync(null, "ix_users", "email"));
            Assert.False(await db.DoesIndexExistAsync(null, "ix_users", "ix_users_lower"));
        }
    }

    [Fact]
    protected virtual async Task An_index_expression_follows_a_renamed_column_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.CreateTableIfNotExistsAsync(IxTable(IxExpression(), IxIncluded("email")));

        DmTable Renamed(string expression)
        {
            var model = IxTable(
                new DmIndex(
                    "ix_users_lower",
                    [new("tenant_id", DmColumnOrder.Descending), DmOrderedColumn.FromExpression(expression)]
                ),
                IxIncluded("mail")
            );
            model.Columns[2].ColumnName = "mail";
            model.Columns[2].PreviousNames = ["email"];
            return model;
        }

        var plan = await db.GetTableReconciliationPlanAsync(Renamed("lower(mail)"), replaceIndexes: true);
        Assert.Empty(plan.IndexReplacements);

        var result = await db.ReconcileTableAsync(Renamed("lower(mail)"), replaceIndexes: true);
        Assert.Single(result.Renamed);
        Assert.Empty(result.ReplacedIndexes);
        Assert.Empty(result.Drift);

        Assert.Equal(
            await db.SupportsIndexExpressionsAsync(),
            await db.DoesIndexExistAsync(null, "ix_users", "ix_users_lower")
        );

        var changed = await db.ReconcileTableAsync(Renamed("upper(mail)"), replaceIndexes: true);
        Assert.Equal(await db.SupportsIndexExpressionsAsync() ? 1 : 0, changed.ReplacedIndexes.Count);
    }

    [Fact]
    protected virtual async Task An_index_that_a_model_cannot_describe_is_not_replaced_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.CreateTableIfNotExistsAsync(IxTable());
        await db.ExecuteAsync(
            db.GetDbProviderType() switch
            {
                DbProviderType.PostgreSql => "CREATE INDEX ix_users_x ON ix_users USING hash (email)",
                DbProviderType.SqlServer => "CREATE CLUSTERED INDEX ix_users_x ON ix_users (email)",
                DbProviderType.MySql => "CREATE INDEX ix_users_x ON ix_users (email(10))",
                _ => "CREATE INDEX ix_users_x ON ix_users (email COLLATE NOCASE)",
            }
        );

        var same = await db.ReconcileTableAsync(
            IxTable(new DmIndex("ix_users_x", [new("email")])),
            replaceIndexes: true
        );
        Assert.Empty(same.Drift);
        Assert.False(same.Changed);

        var other = await db.ReconcileTableAsync(
            IxTable(new DmIndex("ix_users_x", [new("status")])),
            replaceIndexes: true
        );
        Assert.Contains("cannot describe", Assert.Single(other.Drift).Description);
        Assert.False(other.Changed);
    }

    [Fact]
    protected virtual async Task A_column_with_two_indexes_can_be_added_from_attributes_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_attributes");
        await db.CreateTableIfNotExistsAsync(null, "ix_attributes", [new DmColumn("id", typeof(int))]);

        var result = await db.ReconcileTableAsync<IxAttributes>();

        Assert.All(result.Blocked, b => Assert.True(b.Unsupported));
        var indexes = (await db.GetIndexesAsync(null, "ix_attributes")).Select(i => i.IndexName).Order().ToList();
        var expected = new List<string> { "ix_plain" };
        if (await db.SupportsIndexConditionsAsync())
        {
            expected.Add("ix_unique");
        }

        Assert.Equal(expected.Order(), indexes);
        Assert.Empty((await db.GetTableAsync(null, "ix_attributes"))!.UniqueConstraints);
        Assert.False((await db.GetTableReconciliationPlanAsync<IxAttributes>()).HasChanges);
    }

    [Fact]
    protected virtual async Task Unusual_index_declarations_do_not_change_on_every_run_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_odd");
        DmTable Model(params DmIndex[] indexes) =>
            new(
                null,
                "ix_odd",
                [
                    new DmColumn("id", typeof(int)),
                    new DmColumn("resp_code", typeof(string), length: 20) { IsNullable = true },
                    new DmColumn("date", typeof(DateTime)) { IsNullable = true },
                    new DmColumn("created_at", typeof(DateTime)) { IsNullable = true },
                ]
            )
            {
                Indexes =
                [
                    .. indexes.Select(i => new DmIndex(null, "ix_odd", i.IndexName, [.. i.Columns], i.IsUnique)
                    {
                        Condition = i.Condition,
                    }),
                ],
            };

        var model = Model(
            // A column in parentheses, and texts that only look dangerous
            new DmIndex("ix_odd_parentheses", [new("(id)"), new("resp_code")]),
            new DmIndex("ix_odd_words", [new("date")]) { Condition = "resp_code IN ('insert', 'drop; x')" },
            new DmIndex("ix_odd_lower", [new("lower(resp_code)")])
        );
        var created = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.All(created.Blocked, b => Assert.True(b.Unsupported));
        Assert.True(await db.DoesIndexExistAsync(null, "ix_odd", "ix_odd_parentheses"));
        var again = await db.ReconcileTableAsync(model, replaceIndexes: true);
        Assert.Empty(again.ReplacedIndexes);
        Assert.Empty(again.Drift);

        // A column with characters of an expression
        await db.CreateColumnIfNotExistsAsync(null, "ix_odd", "size (cm)", typeof(int), isNullable: true);
        Assert.True(await db.CreateIndexIfNotExistsAsync(null, "ix_odd", "ix_odd_size", [new("size (cm)")]));
        Assert.Null((await db.GetIndexAsync(null, "ix_odd", "ix_odd_size"))!.Columns[0].Expression);

        // Text that DapperMatic refuses blocks that index, and nothing else
        var refused = Model(
            new DmIndex("ix_odd_refused", [new("resp_code")]) { Condition = "id > 1; DROP TABLE ix_odd" },
            new DmIndex("ix_odd_id", [new("id")])
        );
        foreach (var isNew in new[] { false, true })
        {
            if (isNew)
            {
                await db.DropTableIfExistsAsync(null, "ix_odd");
            }

            var result = await db.ReconcileTableAsync(refused);
            Assert.Equal(
                await db.SupportsIndexConditionsAsync(),
                result.Blocked.Any(b => b.Name == "ix_odd_refused" && !b.Unsupported)
            );
            Assert.True(await db.DoesIndexExistAsync(null, "ix_odd", "ix_odd_id"));
        }

        await db.DropTableIfExistsAsync(null, "ix_odd");
    }

    [Fact]
    protected virtual async Task A_unique_index_that_a_foreign_key_needs_is_kept_or_replaced_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync(null, "ix_children");
        await db.DropTableIfExistsAsync(null, "ix_users");
        await db.CreateTableIfNotExistsAsync(IxTable(new DmIndex("ux_users", [new("id"), new("tenant_id")], true)));
        await db.CreateTableIfNotExistsAsync(
            null,
            "ix_children",
            [new DmColumn("user_id", typeof(int)), new DmColumn("tenant_id", typeof(int))],
            foreignKeyConstraints:
            [
                new DmForeignKeyConstraint(
                    "fk_ix",
                    [new("user_id"), new("tenant_id")],
                    "ix_users",
                    [new("id"), new("tenant_id")]
                ),
            ]
        );

        var result = await db.ReconcileTableAsync(
            IxTable(new DmIndex("ux_users", [new("id"), new("tenant_id", DmColumnOrder.Descending)], true)),
            replaceIndexes: true
        );
        var isRefused = db.GetDbProviderType() is DbProviderType.PostgreSql or DbProviderType.SqlServer;
        Assert.Equal(isRefused ? 1 : 0, result.Blocked.Count);
        Assert.Equal(!isRefused && await db.SupportsDescendingIndexesAsync() ? 1 : 0, result.ReplacedIndexes.Count);

        // One that the foreign key cannot use
        result = await db.ReconcileTableAsync(IxTable(new DmIndex("ux_users", [new("id")])), replaceIndexes: true);
        Assert.Single(result.Blocked);
        Assert.True((await db.GetIndexAsync(null, "ix_users", "ux_users"))!.IsUnique);
        await db.DropTableIfExistsAsync(null, "ix_children");
    }

    [DmTable(tableName: "ix_attributes")]
    private sealed class IxAttributes
    {
        [DmColumn("id")]
        public int? Id { get; set; }

        [DmColumn("email", length: 50)]
        [DmIndex(indexName: "ix_plain")]
        [DmIndex(isUnique: true, indexName: "ix_unique", Condition = "id > 5")]
        public string? Email { get; set; }
    }
}
