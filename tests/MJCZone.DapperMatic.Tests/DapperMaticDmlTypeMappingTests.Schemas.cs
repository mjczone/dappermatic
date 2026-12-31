using System.Data;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// A schema per tenant: shared models in one schema, migrated once; every other model in each tenant's.
/// </summary>
public abstract partial class DapperMaticDmlTypeMappingTests
{
    // The same layout in every test class that runs this, so classes running at once agree on it.
    private const string SharedSchema = "sch_shared";

    [Fact]
    protected virtual async Task Schemas_share_some_models_and_keep_the_rest_their_own_Async()
    {
        using var db = await OpenConnectionAsync();
        DmSchemaLayout.Configure(layout => layout.SharedSchema(SharedSchema).Shared<SchPlan>().Shared<SchPlanName>());
        var migrator = new DmMigrator().AddTable<SchPlan>().AddTable<SchProject>().AddTable<SchTask>();
        IDbConnection Connect() => OpenConnectionAsync().GetAwaiter().GetResult();

        if (!db.SupportsSchemas())
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => migrator.MigrateSchemasAsync(Connect, [SharedSchema]));
            return;
        }

        string[] tenants = ["sch_t1", "sch_t2"];
        await DropSchemasAsync(db, [SharedSchema, .. tenants, "sch_t3"]);

        // Single-tenant first: the first tenant beside the shared models, in one schema.
        var first = await migrator.MigrateSchemasAsync(Connect, [SharedSchema]);
        Assert.True(first.Succeeded, Failures(first));
        Assert.True(Assert.Single(first.Schemas).IsShared);
        foreach (var table in new[] { "sch_plans", "sch_projects", "sch_tasks" })
        {
            Assert.True(await db.DoesTableExistAsync(SharedSchema, table));
        }

        // Tenants onboarded later get the per-tenant models only; the shared schema's run finds nothing to do.
        var second = await migrator.MigrateSchemasAsync(Connect, [SharedSchema, .. tenants]);
        Assert.True(second.Succeeded, Failures(second));
        Assert.Equal([SharedSchema, .. tenants], second.Schemas.Select(s => s.SchemaName));
        Assert.All(second.Schemas[0].Result!.Tables, t => Assert.Equal(DmTableMigrationOutcome.Unchanged, t.Outcome));
        foreach (var tenant in tenants)
        {
            Assert.True(await db.DoesTableExistAsync(tenant, "sch_projects"));
            Assert.True(await db.DoesTableExistAsync(tenant, "sch_tasks"));
            Assert.False(await db.DoesTableExistAsync(tenant, "sch_plans"));
        }

        // A schema that fails does not stop the others, and is migrated again next time.
        var calls = 0;
        IDbConnection Flaky() => Interlocked.Increment(ref calls) == 3 ? throw new InvalidOperationException("down") : Connect();
        var third = await migrator.MigrateSchemasAsync(Flaky, [SharedSchema, "sch_t3", .. tenants], maxParallelism: 1);
        Assert.False(third.Succeeded);
        Assert.Equal(["sch_t3"], third.Failed.Select(f => f.SchemaName));
        var fourth = await migrator.MigrateSchemasAsync(Connect, ["sch_t3"]);
        Assert.True(fourth.Succeeded, Failures(fourth));
        Assert.True(await db.DoesTableExistAsync("sch_t3", "sch_projects"));

        // Hooks run in each schema, for the models that go there.
        var hooked = new System.Collections.Concurrent.ConcurrentBag<string>();
        var withHooks = new DmMigrator()
            .AddTable<SchPlan>()
            .AddTable<SchProject>()
            .AddTable<SchTask>()
            .BeforeChanges<SchProject>(hook =>
            {
                hooked.Add($"{hook.SchemaName} {hook.TableName}");
                return Task.CompletedTask;
            })
            .AfterChanges<SchPlan>(hook =>
            {
                hooked.Add($"{hook.SchemaName} {hook.TableName}");
                return Task.CompletedTask;
            });
        var fifth = await withHooks.MigrateSchemasAsync(Connect, tenants, force: true);
        Assert.True(fifth.Succeeded, Failures(fifth));
        Assert.Equal([$"{SharedSchema} sch_plans", "sch_t1 sch_projects", "sch_t2 sch_projects"], hooked.Order());

        // A table that moved to the shared schema is dropped from the tenants', and kept in the shared one.
        await db.CreateTableIfNotExistsAsync(new DmTable("sch_t1", "sch_plans", [new DmColumn(null, "sch_plans", "id", typeof(int))]));
        var moved = await new DmMigrator()
            .AddTable<SchPlan>()
            .AddTable<SchProject>()
            .AddTable<SchTask>()
            .DropTable("sch_plans")
            .MigrateSchemasAsync(Connect, [SharedSchema, .. tenants]);
        Assert.True(moved.Succeeded, Failures(moved));
        Assert.False(await db.DoesTableExistAsync("sch_t1", "sch_plans"));
        Assert.True(await db.DoesTableExistAsync(SharedSchema, "sch_plans"));

        // Every tenant's invoices reference the shared plans, and their own projects.
        var withInvoices = new DmMigrator().AddTable<SchInvoice>().AddTable<SchPlan>().AddTable<SchProject>();
        var sixth = await withInvoices.MigrateSchemasAsync(Connect, [SharedSchema, .. tenants]);
        Assert.True(sixth.Succeeded, Failures(sixth));
        foreach (var schema in tenants.Prepend(SharedSchema))
        {
            var invoices = (await db.GetTableAsync(schema, "sch_invoices"))!;
            var toPlan = invoices.ForeignKeyConstraints.Single(fk => fk.ReferencedTableName == "sch_plans");
            var toProject = invoices.ForeignKeyConstraints.Single(fk => fk.ReferencedTableName == "sch_projects");
            Assert.Equal(schema == SharedSchema ? null : SharedSchema, toPlan.ReferencedSchemaName);
            Assert.Null(toProject.ReferencedSchemaName);
        }

        var seventh = await withInvoices.MigrateSchemasAsync(Connect, tenants, force: true);
        Assert.True(seventh.Succeeded, Failures(seventh));
        Assert.All(seventh.Schemas.SelectMany(s => s.Result!.Tables), t => Assert.False(t.Reconciliation!.Changed));
        Assert.All(seventh.Schemas.SelectMany(s => s.Result!.Tables), t => Assert.Empty(t.Reconciliation!.Drift));

        // The default schema by its name means the same as a model without a schema.
        var byName = new DmTable(null, "sch_invoices", [new DmColumn(null, "sch_invoices", "plan_id", typeof(int))])
        {
            ForeignKeyConstraints =
            [
                new DmForeignKeyConstraint(
                    null, "sch_invoices", (await db.GetTableAsync("sch_t1", "sch_invoices"))!.ForeignKeyConstraints.Single(fk => fk.ReferencedTableName == "sch_plans").ConstraintName,
                    [new("plan_id")], "sch_plans", [new("id")],
                    referencedSchemaName: db.GetDbProviderType() == DbProviderType.SqlServer ? "dbo" : "public"
                ),
            ],
        };
        var eighth = await new DmMigrator().AddTable<SchPlan>().AddTable(byName).MigrateSchemasAsync(Connect, ["sch_t1"], force: true);
        Assert.True(eighth.Succeeded, Failures(eighth));
        Assert.DoesNotContain(
            eighth.Schemas.SelectMany(s => s.Result!.Tables).SelectMany(t => t.Reconciliation!.Drift),
            d => d.ElementType == DmSchemaElementType.ForeignKeyConstraint
        );

        // The model itself still says nothing about schemas.
        Assert.All(DmTableFactory.GetTable(typeof(SchInvoice)).ForeignKeyConstraints, fk => Assert.Null(fk.ReferencedSchemaName));

        await DropSchemasAsync(db, [SharedSchema, .. tenants, "sch_t3"]);
    }

    // SQL Server runs in different schemas deadlocked on its catalog on most runs, each scanning catalog rows the
    // others had changed, until runs read without shared locks.
    [Fact]
    protected virtual async Task Schemas_migrate_in_parallel_without_deadlocks_Async()
    {
        using var db = await OpenConnectionAsync();
        if (!db.SupportsSchemas())
        {
            Output.WriteLine("This test requires a database that supports schemas.");
            return;
        }

        DmSchemaLayout.Configure(layout => layout.SharedSchema(SharedSchema).Shared<SchPlan>().Shared<SchPlanName>());
        var retries = 0;
        var options = new DmMigrationOptions
        {
            Log = e =>
            {
                if (e.Kind == DmMigrationEventKind.Retrying)
                {
                    Interlocked.Increment(ref retries);
                }
            },
        };
        var migrator = new DmMigrator(options)
            .AddTable<SchPlan>()
            .AddTable<SchProject>()
            .AddTable<SchTask>()
            .AddTable<SchInvoice>()
            .AddView<SchPlanName>()
            .AddView<SchTaskTitle>()
            .AddFunction<SchTwice>();
        if (await db.SupportsSequencesAsync())
        {
            migrator.AddSequence(new DmSequence(null, "sch_numbers"));
        }

        IDbConnection Connect() => OpenConnectionAsync().GetAwaiter().GetResult();
        string[] tenants = [.. Enumerable.Range(1, 6).Select(i => $"sch_p{i}")];
        await DropSchemasAsync(db, [SharedSchema, .. tenants]);

        var result = await migrator.MigrateSchemasAsync(Connect, [SharedSchema, .. tenants], maxParallelism: tenants.Length);
        Assert.True(result.Succeeded, Failures(result));
        Assert.Equal(0, retries);
        foreach (var tenant in tenants)
        {
            Assert.True(await db.DoesTableExistAsync(tenant, "sch_tasks"));
            Assert.Equal(["sch_task_titles"], await db.GetViewNamesAsync(tenant));
            Assert.Equal(await db.SupportsSequencesAsync(), await db.DoesSequenceExistAsync(tenant, "sch_numbers"));
        }

        // The shared view is only in the shared schema, and the declared drops happen in every schema
        Assert.Contains("sch_plan_names", await db.GetViewNamesAsync(SharedSchema));
        result = await new DmMigrator(options)
            .DropView("sch_task_titles")
            .DropFunction("sch_twice")
            .DropSequence("sch_numbers")
            .MigrateSchemasAsync(Connect, [SharedSchema, .. tenants], maxParallelism: tenants.Length);
        Assert.True(result.Succeeded, Failures(result));
        Assert.All(tenants, tenant => Assert.Contains(result.Schemas.Single(o => o.SchemaName == tenant).Result!.ObjectDrops, d => d.Dropped));
        Assert.Empty(await db.GetViewNamesAsync(tenants[0]));

        await DropSchemasAsync(db, [SharedSchema, .. tenants]);
    }

    private static string Failures(DmSchemaMigrationResult result) =>
        string.Join("; ", result.Failed.Select(f => $"{f.SchemaName}: {f.Exception}"));

    private static async Task DropSchemasAsync(IDbConnection db, IEnumerable<string> schemas)
    {
        // Invoices first, in every schema: they reference the shared plans.
        foreach (var schema in schemas)
        {
            await db.DropViewIfExistsAsync(schema, "sch_plan_names");
            await db.DropViewIfExistsAsync(schema, "sch_task_titles");
            await db.DropTableIfExistsAsync(schema, "sch_invoices");
            if (await db.SupportsSequencesAsync())
            {
                await db.DropSequenceIfExistsAsync(schema, "sch_numbers");
            }

            if (db.GetDbProviderType() == DbProviderType.SqlServer)
            {
                await db.SqlServer().DropFunctionIfExistsAsync(schema, "sch_twice");
            }
        }

        foreach (var schema in schemas)
        {
            foreach (var table in new[] { "sch_invoices", "sch_tasks", "sch_projects", "sch_plans", "dm_table_state" })
            {
                await db.DropTableIfExistsAsync(schema, table);
            }

            await db.DropSchemaIfExistsAsync(schema);
        }
    }
}

// A deployment with a schema per tenant: plans shared, projects and their tasks in each tenant's schema.
[DmTable(tableName: "sch_plans")]
public class SchPlan
{
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("name", length: 50)]
    public string Name { get; set; } = string.Empty;
}

// A shared view, and one in every schema
[DmView("SELECT name FROM {schema}.sch_plans", viewName: "sch_plan_names")]
public class SchPlanName { }

[DmView("SELECT title FROM {schema}.sch_tasks", viewName: "sch_task_titles")]
public class SchTaskTitle { }

[DmPostgreSqlFunction("sch_twice", "integer", "SELECT n * 2", parameters: "n integer")]
[DmSqlServerFunction("sch_twice", "int", "RETURN @n * 2", parameters: "@n int")]
public class SchTwice { }

[DmTable(tableName: "sch_projects")]
public class SchProject
{
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("plan_id")]
    public int PlanId { get; set; }

    [DmColumn("name", length: 50)]
    public string Name { get; set; } = string.Empty;
}

[DmTable(tableName: "sch_tasks")]
public class SchTask
{
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("project_id", isForeignKey: true, referencedTableName: "sch_projects", referencedColumnName: "id")]
    public int ProjectId { get; set; }

    [DmColumn("title", length: 50)]
    public string Title { get; set; } = string.Empty;
}

// A table in every schema with foreign keys to a shared one and to one of its own schema.
[DmTable(tableName: "sch_invoices")]
public class SchInvoice
{
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("plan_id", isForeignKey: true, referencedTableName: "sch_plans", referencedColumnName: "id")]
    public int PlanId { get; set; }

    [DmColumn("project_id")]
    [DmForeignKeyConstraint(referencedType: typeof(SchProject), referencedColumnNames: new[] { "id" })]
    public int ProjectId { get; set; }
}
