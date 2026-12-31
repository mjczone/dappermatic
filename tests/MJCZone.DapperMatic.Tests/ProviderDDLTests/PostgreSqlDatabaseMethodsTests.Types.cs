using System.Data;
using System.Data.Common;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Migrations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests.ProviderDDLTests;

public abstract partial class PostgreSqlDatabaseMethodsTests<TDatabaseFixture>
{
    [Fact]
    public async Task Enums_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();

        Assert.False(await pg.DoesEnumExistAsync("rls", "mood"));
        Assert.True(await pg.CreateEnumIfNotExistsAsync("rls", "mood", ["Bad", "It's ok"]));
        Assert.False(await pg.CreateEnumIfNotExistsAsync("rls", "MOOD", ["Bad"]));
        Assert.True(await pg.DoesEnumExistAsync("rls", "mood"));
        Assert.Equal(["mood"], await pg.GetEnumNamesAsync("rls", "mo*"));
        Assert.Empty(await pg.GetEnumsAsync("rls", "x*"));
        var stored = (await pg.GetEnumAsync("rls", "mood"))!;
        Assert.Equal(["Bad", "It's ok"], stored.Values.Select(v => v.Label));
        Assert.True(stored.HasCasts);
        Assert.Null(stored.NumberType);
        Assert.Equal("rls", stored.SchemaName);

        // A value before, between and after the others, and one with another name
        var changed = new DmPostgreSqlEnum(
            "mood",
            [new("Awful"), new("Bad"), new("Fair"), new("Good", previousNames: ["It's ok"]), new("Best")],
            "rls"
        );
        Assert.True(await pg.AlterEnumIfExistsAsync(changed));
        Assert.Equal(
            ["Awful", "Bad", "Fair", "Good", "Best"],
            (await pg.GetEnumAsync("rls", "mood"))!.Values.Select(v => v.Label)
        );
        var fewer = new DmPostgreSqlEnum("mood", ["Awful", "Bad"], "rls");
        Assert.Contains(
            "cannot remove",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => pg.AlterEnumIfExistsAsync(fewer))).Message
        );

        Assert.True(await pg.RenameEnumIfExistsAsync("rls", "mood", "feeling"));
        Assert.False(await pg.RenameEnumIfExistsAsync("rls", "mood", "feeling"));
        await db.ExecuteAsync("CREATE TABLE rls.uses (feeling rls.feeling)");
        await Assert.ThrowsAnyAsync<DbException>(() => pg.DropEnumIfExistsAsync("rls", "feeling"));
        Assert.True((await pg.GetEnumAsync("rls", "feeling"))!.HasCasts);
        await db.ExecuteAsync("DROP TABLE rls.uses");
        Assert.True(await pg.DropEnumIfExistsAsync("rls", "feeling"));
        Assert.False(await pg.DropEnumIfExistsAsync("rls", "feeling"));

        // From a .NET enum
        Assert.True(await pg.CreateEnumIfNotExistsAsync<TypeColor>());
        Assert.True(await pg.AlterEnumIfExistsAsync<TypeColor>());
        var color = (await pg.GetEnumAsync("rls", "type_color"))!;
        Assert.Equal([("Red", -1L), ("Green", 5L)], color.Values.Select(v => (v.Label, v.Number!.Value)));
        Assert.Equal("bigint", color.NumberType);
        Assert.True(await pg.DropEnumIfExistsAsync("rls", "type_color"));
        Assert.Equal(
            0,
            await db.ExecuteScalarAsync<int>(
                "SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'rls' AND proname LIKE 'type_color%'"
            )
        );

        Assert.Throws<ArgumentException>(() => DmPostgreSqlEnum.FromType<TypeSigned>("type_signed"));
        Assert.Throws<ArgumentException>(() => DmPostgreSqlEnum.FromType<TypeUnsigned>("type_unsigned"));
        Assert.Throws<ArgumentException>(() => DmPostgreSqlEnum.FromType<TypeFlags>("type_flags"));
        Assert.Throws<ArgumentException>(() => DmPostgreSqlEnum.FromType<TypeTwice>("type_twice"));
        Assert.Throws<ArgumentException>(() => DmPostgreSqlEnum.FromType<TypeColorWithoutAttribute>());
        await Assert.ThrowsAsync<ArgumentException>(() => pg.CreateEnumIfNotExistsAsync("rls", "my-mood", ["a"]));
    }

    [Fact]
    public async Task Domains_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();

        Assert.True(await pg.CreateDomainIfNotExistsAsync("rls", "email", "varchar(80)", "VALUE LIKE '%@%'"));
        Assert.False(await pg.CreateDomainIfNotExistsAsync("rls", "email", "text"));
        Assert.True(await pg.DoesDomainExistAsync("rls", "email"));
        Assert.Equal(["email"], await pg.GetDomainNamesAsync("rls"));
        var stored = (await pg.GetDomainAsync("rls", "email"))!;
        Assert.Equal("character varying(80)", stored.DataType);
        Assert.Contains("%@%", stored.Check, StringComparison.Ordinal);
        Assert.True(stored.IsNullable);

        await db.ExecuteAsync("CREATE TABLE rls.uses (email rls.email); INSERT INTO rls.uses VALUES ('a@b.org')");
        await Assert.ThrowsAnyAsync<DbException>(() =>
            pg.AlterDomainIfExistsAsync(new("email", "varchar(80)", "VALUE LIKE '%.com'", "rls"))
        );
        Assert.Equal(stored.Check, (await pg.GetDomainAsync("rls", "email"))!.Check);
        var stricter = new DmPostgreSqlDomain("email", "varchar(80)", "length(VALUE) > 3", "rls", "'x@y.org'", isNullable: false);
        Assert.True(await pg.AlterDomainIfExistsAsync(stricter));
        stored = (await pg.GetDomainAsync("rls", "email"))!;
        Assert.Contains("length", stored.Check, StringComparison.Ordinal);
        Assert.Contains("x@y.org", stored.DefaultExpression, StringComparison.Ordinal);
        Assert.False(stored.IsNullable);
        Assert.True(await pg.AlterDomainIfExistsAsync(new("email", "varchar(80)", schemaName: "rls")));
        stored = (await pg.GetDomainAsync("rls", "email"))!;
        Assert.Equal((null, null, true), (stored.Check, stored.DefaultExpression, stored.IsNullable));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pg.AlterDomainIfExistsAsync(new("email", "text", schemaName: "rls")));

        Assert.True(await pg.RenameDomainIfExistsAsync("rls", "email", "address"));
        await Assert.ThrowsAnyAsync<DbException>(() => pg.DropDomainIfExistsAsync("rls", "address"));
        await db.ExecuteAsync("DROP TABLE rls.uses");
        Assert.True(await pg.DropDomainIfExistsAsync("rls", "address"));
        Assert.False(await pg.DropDomainIfExistsAsync("rls", "address"));
        Assert.Null(await pg.GetDomainAsync("rls", "address"));

        await Assert.ThrowsAsync<ArgumentException>(() => pg.CreateDomainIfNotExistsAsync("rls", "x", "text; DROP TABLE y"));
        foreach (var type in new[] { "text CONSTRAINT \"", "\"text", "text\"a\"", "\"a\"\"b\"", "text -- " })
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                pg.CreateDomainIfNotExistsAsync(new("x", type, schemaName: "rls", defaultExpression: "a\" NOT NULL; DROP TABLE y; -- \"b"))
            );
        }

        foreach (var type in new[] { "varchar (80)", "timestamp(3) with time zone", "double precision", "pg_catalog.\"numeric\"(8, 2)[]" })
        {
            Assert.True(await pg.CreateDomainIfNotExistsAsync("rls", "x", type));
            Assert.True(await pg.DropDomainIfExistsAsync("rls", "x"));
        }

        await Assert.ThrowsAnyAsync<ArgumentException>(() => pg.CreateDomainIfNotExistsAsync("rls", "x", "text", "true); DROP TABLE y; --"));
    }

    [Fact]
    public async Task Extensions_have_the_standard_methods_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();

        // The test database has it already
        await pg.DropExtensionIfExistsAsync("uuid-ossp");
        Assert.True(await pg.CreateExtensionIfNotExistsAsync("uuid-ossp", "rls"));
        Assert.False(await pg.CreateExtensionIfNotExistsAsync("uuid-ossp"));
        Assert.True(await pg.DoesExtensionExistAsync("uuid-ossp"));
        Assert.Equal(["uuid-ossp"], await pg.GetExtensionNamesAsync("uuid-*"));
        Assert.True(await pg.CreateExtensionIfNotExistsAsync("pg_prewarm", "rls"));
        Assert.Equal(["pg_prewarm"], await pg.GetExtensionNamesAsync("pg_prewarm"));
        Assert.Equal(["pg_prewarm"], await pg.GetExtensionNamesAsync("pg?pre*"));
        Assert.True(await pg.DropExtensionIfExistsAsync("pg_prewarm"));
        var stored = (await pg.GetExtensionAsync("uuid-ossp"))!;
        Assert.Equal("rls", stored.SchemaName);
        Assert.NotNull(stored.Version);
        Assert.True(await pg.AlterExtensionIfExistsAsync(new("uuid-ossp", "public", stored.Version)));
        Assert.Equal("public", (await pg.GetExtensionAsync("uuid-ossp"))!.SchemaName);
        Assert.True(await pg.DropExtensionIfExistsAsync("uuid-ossp"));
        Assert.False(await pg.DropExtensionIfExistsAsync("uuid-ossp"));

        Assert.True(await pg.CreateExtensionIfNotExistsAsync("uuid-ossp"));

        // plpgsql demands its own schema, and is always there
        Assert.False(await pg.CreateExtensionIfNotExistsAsync("plpgsql"));
    }

    [Fact]
    public async Task Types_of_a_model_are_migrated_and_read_back_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        var table = DmTableFactory.GetTable(typeof(TypedOrder));
        Assert.Equal(
            ["type_status", "type_small", "type_color", "type_email", "citext"],
            table.ProviderElements.Select(e => e.Name).OrderBy(n => n switch { "type_status" => 0, "type_small" => 1, "type_color" => 2, "type_email" => 3, _ => 4 })
        );

        var result = await PolicyMigrator(table).MigrateAsync(db);
        Assert.True(result.IsComplete);
        var changes = result.Tables[0].Reconciliation!.ProviderElementChanges;
        Assert.Equal(changes.Count, changes.Select(c => (c.Kind, c.Name)).Distinct().Count());
        Assert.Contains(changes, c => c is { Kind: "enum", Name: "type_status", ChangeType: DmProviderElementChangeType.Created });
        Assert.Contains(changes, c => c is { Kind: "domain", Name: "type_email" });

        // Dapper writes and reads the values without any other setup
        var order = new TypedOrder
        {
            Id = 1,
            Status = TypeStatus.Shipped,
            Small = TypeSmall.B,
            Color = TypeColor.Red,
            Email = "a@b.org",
            Name = "Case",
        };
        await db.ExecuteAsync(
            "INSERT INTO rls.typed_orders (id, status, small, color, email, name) VALUES (@Id, @Status, @Small, @Color, @Email, @Name)",
            order
        );
        await db.ExecuteAsync("INSERT INTO rls.typed_orders (id, status, email, name) VALUES (2, @s, 'b@b.org', 'n')", new { s = "Pending" });
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.ExecuteAsync("INSERT INTO rls.typed_orders (id, status, email, name) VALUES (3, @s, 'b@b.org', 'n')", new { s = 99 })
        );
        var read = await db.QuerySingleAsync<TypedOrder>("SELECT * FROM rls.typed_orders WHERE name = 'CASE'");
        Assert.Equal((order.Status, order.Small, order.Color, order.Email), (read.Status, read.Small, read.Color, read.Email));
        Assert.Null((await db.QuerySingleAsync<TypedOrder>("SELECT * FROM rls.typed_orders WHERE id = 2")).Small);
        Assert.Equal(
            1,
            await db.QuerySingleAsync<int>("SELECT id FROM rls.typed_orders WHERE status = @s::rls.type_status", new { s = TypeStatus.Shipped })
        );

        // Nothing is left to do
        result = await PolicyMigrator(table).MigrateAsync(db, force: true);
        var again = result.Tables[0].Reconciliation!;
        Assert.Empty(again.ProviderElementChanges);
        Assert.True(again.Drift.Count == 0, string.Join("\n", again.Drift));

        await db.ExecuteAsync("DELETE FROM rls.typed_orders");
        var model = await AssertCreatesTheSameAgainAsync(db, "rls", "typed_orders");
        Assert.Equal(5, model.ProviderElements.Count);
        Assert.Null(model.ProviderElements.OfType<DmPostgreSqlEnum>().First().SchemaName);

        // Also when the types have to be created with it
        await db.DropTableIfExistsAsync("rls", "typed_orders");
        foreach (var name in await pg.GetEnumNamesAsync("rls"))
        {
            await pg.DropEnumIfExistsAsync("rls", name);
        }

        await pg.DropDomainIfExistsAsync("rls", "type_email");
        Assert.True(await db.CreateTableIfNotExistsAsync(model));
        var recreated = (await db.GetTableAsync("rls", "typed_orders"))!;
        Assert.Equal(DmTableFingerprint.Compute(model), DmTableFingerprint.Compute(recreated));
        Assert.Equal(3, (await pg.GetEnumsAsync("rls")).Count);
    }

    [Fact]
    public async Task Changed_types_of_a_model_are_migrated_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var first = TypeTable(
            new DmPostgreSqlEnum("mood", [new("Bad", 0), new("Sent", 1)], numberType: "integer"),
            new DmPostgreSqlDomain("code", "text", "VALUE <> ''")
        );
        Assert.True((await PolicyMigrator(first).MigrateAsync(db)).IsComplete);
        await db.ExecuteAsync("INSERT INTO rls.typed (id, mood, code) VALUES (1, 1, 'abc')");

        // In one run: a new value that is a default at once, a renamed value, and a changed domain
        var second = TypeTable(
            new DmPostgreSqlEnum(
                "feeling",
                [new("Bad", 0), new("Fair", 5), new("Shipped", 1, ["Sent"])],
                numberType: "integer",
                previousNames: ["mood"]
            ),
            new DmPostgreSqlDomain("code", "text", "length(VALUE) < 10")
        );
        second.Columns.Single(c => c.ColumnName == "mood").SetProviderDataType(DbProviderType.PostgreSql, "feeling");
        second.Columns.Add(
            new DmColumn("rls", "typed", "other", typeof(string), new() { [DbProviderType.PostgreSql] = "feeling" }, defaultExpression: "'Fair'")
        );
        var result = await PolicyMigrator(second).MigrateAsync(db);
        Assert.True(result.IsComplete);
        var reconciliation = result.Tables[0].Reconciliation!;
        Assert.True(reconciliation.Drift.Count == 0, string.Join("\n", reconciliation.Drift));
        Assert.Equal(
            ["Changed code", "Created mood.Fair", "Renamed feeling", "Renamed feeling.Shipped"],
            reconciliation.ProviderElementChanges.Select(c => $"{c.ChangeType} {c.Name.Replace("feeling.Fair", "mood.Fair", StringComparison.Ordinal)}").Order(StringComparer.Ordinal)
        );
        await db.ExecuteAsync("INSERT INTO rls.typed (id, mood, code) VALUES (2, @m, 'x'), (3, @n, 'y')", new { m = 5, n = 1 });
        Assert.Equal(
            ["Shipped Fair", "Fair Fair", "Shipped Fair"],
            await db.QueryAsync<string>("SELECT mood || ' ' || other FROM rls.typed ORDER BY id")
        );
        Assert.Empty((await PolicyMigrator(second).MigrateAsync(db, force: true)).Tables[0].Reconciliation!.ProviderElementChanges);

        // A removed value is only reported, and a check that the rows break is blocked
        var third = TypeTable(
            new DmPostgreSqlEnum("feeling", [new("Bad", 0), new("Shipped", 1)], numberType: "integer"),
            new DmPostgreSqlDomain("code", "text", "length(VALUE) = 1")
        );
        third.Columns.Single(c => c.ColumnName == "mood").SetProviderDataType(DbProviderType.PostgreSql, "feeling");
        result = await PolicyMigrator(third).MigrateAsync(db);
        Assert.False(result.IsComplete);
        reconciliation = result.Tables[0].Reconciliation!;
        Assert.Equal("code", Assert.Single(reconciliation.Blocked).Name);
        Assert.Contains(reconciliation.Drift, d => d.Name == "feeling.Fair");
        Assert.Empty(reconciliation.ProviderElementChanges);
        await db.ExecuteAsync("UPDATE rls.typed SET code = 'z'");
        Assert.True((await PolicyMigrator(third).MigrateAsync(db)).IsComplete);

        // Reconcile adds what is missing, and reports the rest
        var fourth = TypeTable(
            new DmPostgreSqlEnum("feeling", [new("Bad", 0), new("Shipped", 1), new("Lost", 7)], numberType: "integer"),
            new DmPostgreSqlDomain("code", "text")
        );
        fourth.Columns.Single(c => c.ColumnName == "mood").SetProviderDataType(DbProviderType.PostgreSql, "feeling");
        var plan = await db.GetTableReconciliationPlanAsync(fourth);
        Assert.Contains(plan.ProviderElementChanges, c => c.Name == "feeling.Lost");
        var reconciled = await db.ReconcileTableAsync(fourth);
        Assert.Contains(reconciled.ProviderElementChanges, c => c.Name == "feeling.Lost");
        Assert.Contains(reconciled.Drift, d => d.Name == "code");
        await db.ExecuteAsync("INSERT INTO rls.typed (id, mood, code) VALUES (4, 7, 'x')");
    }

    [Fact]
    public async Task Types_that_do_not_fit_are_refused_or_reported_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();

        // A column of numbers stays one
        await db.ExecuteAsync("CREATE TABLE rls.typed (id int PRIMARY KEY, mood int NOT NULL, code text NOT NULL)");
        var table = TypeTable(new DmPostgreSqlEnum("mood", ["Bad"]), new DmPostgreSqlDomain("code", "text"));
        var result = await PolicyMigrator(table).MigrateAsync(db);
        Assert.Contains(result.Tables[0].Reconciliation!.Drift, d => d.Name == "mood" && d.Description.Contains("integer", StringComparison.Ordinal));

        await db.ExecuteAsync("INSERT INTO rls.typed (id, mood, code) VALUES (1, 0, 'x')");
        await db.PostgreSql().DropEnumIfExistsAsync("rls", "mood");
        table = TypeTable(new DmPostgreSqlEnum("mood", [new("Bad", 0)], numberType: "integer"), new DmPostgreSqlDomain("code", "text"));
        await PolicyMigrator(table).MigrateAsync(db);
        Assert.True(await db.AlterColumnIfExistsAsync(table.Columns[1]));
        Assert.True(await db.AlterColumnIfExistsAsync("rls", "typed", "code", "rls.code", isNullable: false));
        Assert.Equal("Bad", await db.ExecuteScalarAsync<string>("SELECT mood FROM rls.typed"));
        Assert.Empty((await PolicyMigrator(table).MigrateAsync(db, force: true)).Tables[0].Reconciliation!.Drift);

        // Two declarations of one type
        var other = new DmTable("rls", "other", [new DmColumn("rls", "other", "id", typeof(int), isPrimaryKey: true)])
        {
            ProviderElements = [new DmPostgreSqlEnum("mood", ["Bad", "Good"])],
        };
        await Assert.ThrowsAsync<InvalidOperationException>(() => PolicyMigrator(table, other).MigrateAsync(db, force: true));
        Assert.False(await db.DoesTableExistAsync("rls", "other"));

        // Without casts, a parameter needs one in the SQL
        var plain = new DmPostgreSqlEnum("plain", ["a"], "rls", hasCasts: false);
        await db.PostgreSql().CreateEnumIfNotExistsAsync(plain);
        Assert.False((await db.PostgreSql().GetEnumAsync("rls", "plain"))!.HasCasts);
    }

    [Fact]
    public async Task Connections_that_create_the_same_types_wait_for_each_other_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync("DROP SCHEMA IF EXISTS rls_a CASCADE; DROP SCHEMA IF EXISTS rls_b CASCADE; DROP SCHEMA IF EXISTS rls_c CASCADE");
        var schemas = new[] { "rls_a", "rls_b", "rls_c" };
        var runs = schemas.Select(schema =>
            Task.Run(async () =>
            {
                using var own = await OpenAnotherConnectionAsync();
                var table = new DmTable(
                    schema,
                    "typed",
                    [
                        new DmColumn(schema, "typed", "id", typeof(int), isPrimaryKey: true),
                        new DmColumn(schema, "typed", "mood", typeof(string), new() { [DbProviderType.PostgreSql] = "rls.shared_mood" }),
                        new DmColumn(schema, "typed", "own", typeof(string), new() { [DbProviderType.PostgreSql] = "own_mood" }),
                    ]
                )
                {
                    ProviderElements =
                    [
                        new DmPostgreSqlExtension("hstore"),
                        new DmPostgreSqlEnum("shared_mood", ["a", "b"], "rls"),
                        new DmPostgreSqlEnum("own_mood", ["c"]),
                    ],
                };
                var migrator = new DmMigrator(new DmMigrationOptions { SchemaName = schema }).AddTable(table);
                return await migrator.MigrateAsync(own);
            })
        );
        Assert.All(await Task.WhenAll(runs), r => Assert.True(r.IsComplete));
        var pg = db.PostgreSql();
        Assert.True(await pg.DoesEnumExistAsync("rls", "shared_mood"));
        foreach (var schema in schemas)
        {
            Assert.Equal(["own_mood"], await pg.GetEnumNamesAsync(schema));
            var read = (await db.GetTableAsync(schema, "typed"))!;
            Assert.Equal("rls", read.ProviderElements.OfType<DmPostgreSqlEnum>().Single(e => e.Name == "shared_mood").SchemaName);
            await db.ExecuteAsync($"DROP SCHEMA {schema} CASCADE");
        }
    }

    [Fact]
    public async Task An_older_version_does_not_bring_back_a_renamed_value_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable[] Version(DmPostgreSqlEnum mood) =>
            [
                .. new[] { "first", "second" }.Select(name => new DmTable(
                    "rls",
                    name,
                    [
                        new DmColumn("rls", name, "id", typeof(int), isPrimaryKey: true),
                        new DmColumn("rls", name, "mood", typeof(string), new() { [DbProviderType.PostgreSql] = "mood" }),
                    ]
                )
                {
                    ProviderElements = [mood],
                }),
            ];
        var older = Version(new DmPostgreSqlEnum("mood", ["Bad", "Sent"]));
        var newer = Version(new DmPostgreSqlEnum("mood", [new("Bad"), new("Shipped", previousNames: ["Sent"])]));
        Assert.True((await PolicyMigrator(older).MigrateAsync(db)).IsComplete);
        Assert.True((await PolicyMigrator(newer).MigrateAsync(db)).IsComplete);
        var result = await PolicyMigrator(older).MigrateAsync(db);
        Assert.Equal(2, result.Superseded.Count);
        Assert.Equal(["Bad", "Shipped"], (await db.PostgreSql().GetEnumAsync("rls", "mood"))!.Values.Select(v => v.Label));
    }

    [Fact]
    public async Task Types_of_a_schema_outside_the_search_path_are_kept_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var first = TypeTable(new DmPostgreSqlEnum("mood", ["Bad"]), new DmPostgreSqlDomain("code", "text"));
        Assert.True((await PolicyMigrator(first).MigrateAsync(db)).IsComplete);

        // The type of a column that only becomes nullable is not touched, so a view does not matter
        await db.ExecuteAsync("CREATE VIEW rls.typed_view AS SELECT * FROM rls.typed");
        var second = TypeTable(new DmPostgreSqlEnum("mood", ["Bad"]), new DmPostgreSqlDomain("code", "text"));
        second.Columns[1].IsNullable = true;
        var result = await PolicyMigrator(second).MigrateAsync(db);
        Assert.True(result.IsComplete, string.Join("\n", result.Tables[0].Reconciliation!.Blocked));
        Assert.True((await db.GetColumnAsync("rls", "typed", "mood"))!.IsNullable);
        second.Columns[2].IsNullable = true;
        Assert.True(await db.AlterColumnIfExistsAsync(second.Columns[2]));
        Assert.True((await db.GetColumnAsync("rls", "typed", "code"))!.IsNullable);

        // Two types with one name, and a schema with a name that DapperMatic does not support
        await db.ExecuteAsync(
            """
            DROP VIEW rls.typed_view;
            DROP SCHEMA IF EXISTS "rls-odd" CASCADE;
            DROP TYPE IF EXISTS public.mood;
            CREATE SCHEMA "rls-odd";
            CREATE TYPE "rls-odd".odd AS ENUM ('x');
            CREATE DOMAIN "rls-odd".odd_text AS text;
            CREATE TYPE public.mood AS ENUM ('Public');
            CREATE TABLE rls.moods (a public.mood, b rls.mood, c "rls-odd".odd, d "rls-odd".odd_text);
            """
        );
        var read = (await db.GetTableAsync("rls", "moods"))!;
        Assert.Equal(
            ["public.mood", "mood", "\"rls-odd\".odd", "\"rls-odd\".odd_text"],
            read.Columns.Select(c => c.GetProviderDataType(DbProviderType.PostgreSql))
        );
        Assert.Equal(4, read.ProviderElements.Count);
        await db.ExecuteAsync("ALTER TABLE rls.moods DROP COLUMN c, DROP COLUMN d");
        await AssertCreatesTheSameAgainAsync(db, "rls", "moods");
        await db.ExecuteAsync("DROP TABLE rls.moods; DROP TYPE public.mood; DROP SCHEMA \"rls-odd\" CASCADE");
    }

    [Fact]
    public async Task Types_that_are_based_on_other_types_are_created_in_order_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        DmTable Table(string moodName, params string[] previousNames) =>
            new(
                "rls",
                "based",
                [
                    new DmColumn("rls", "based", "id", typeof(int), isPrimaryKey: true),
                    new DmColumn("rls", "based", "contact", typeof(string), new() { [DbProviderType.PostgreSql] = "contact" }),
                    new DmColumn("rls", "based", "moods", typeof(string), new() { [DbProviderType.PostgreSql] = "all_moods" }, isNullable: true),
                ]
            )
            {
                ProviderElements =
                [
                    new DmPostgreSqlDomain("contact", "zbase", "length(VALUE) > 3"),
                    new DmPostgreSqlDomain("all_moods", $"{moodName}[]"),
                    new DmPostgreSqlDomain("zbase", "varchar(80)", "VALUE <> ''"),
                    new DmPostgreSqlEnum(moodName, ["Bad"], previousNames: previousNames),
                ],
            };
        Assert.True((await PolicyMigrator(Table("mood")).MigrateAsync(db)).IsComplete);
        var again = (await PolicyMigrator(Table("mood")).MigrateAsync(db, force: true)).Tables[0].Reconciliation!;
        Assert.Empty(again.ProviderElementChanges);
        Assert.True(again.Drift.Count == 0, string.Join("\n", again.Drift));
        Assert.Equal("zbase", (await db.PostgreSql().GetDomainAsync("rls", "contact"))!.DataType);

        var model = await AssertCreatesTheSameAgainAsync(db, "rls", "based");
        await db.ExecuteAsync("DROP SCHEMA rls CASCADE; CREATE SCHEMA rls");
        Assert.True(await db.CreateTableIfNotExistsAsync(model));

        // A new domain on an enum type that gets its name only in the migration itself
        var renamed = Table("feeling", "mood");
        renamed.ProviderElements.Add(new DmPostgreSqlDomain("best_mood", "feeling"));
        var result = await PolicyMigrator(renamed).MigrateAsync(db);
        Assert.True(result.IsComplete);
        Assert.Equal("feeling", (await db.PostgreSql().GetDomainAsync("rls", "best_mood"))!.DataType);
        Assert.Empty((await PolicyMigrator(renamed).MigrateAsync(db, force: true)).Tables[0].Reconciliation!.Drift);
    }

    [Fact]
    public async Task Names_of_types_and_values_can_be_used_again_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        DmPostgreSqlEnum Mood(string name, params DmPostgreSqlEnumValue[] values) => new(name, values, "rls", numberType: "integer");

        // The number function follows the name of its type
        await pg.CreateEnumIfNotExistsAsync(Mood("mood", new DmPostgreSqlEnumValue("Active", 0)));
        Assert.True(await pg.RenameEnumIfExistsAsync("rls", "mood", "feeling"));
        Assert.True(await pg.CreateEnumIfNotExistsAsync(Mood("mood", new DmPostgreSqlEnumValue("Other", 0))));
        var longName = new string('x', 55);
        Assert.True(await pg.CreateEnumIfNotExistsAsync(Mood(longName + "a", new DmPostgreSqlEnumValue("A", 0))));
        Assert.True(await pg.CreateEnumIfNotExistsAsync(Mood(longName + "b", new DmPostgreSqlEnumValue("B", 0))));
        await db.ExecuteAsync("CREATE TABLE rls.uses (feeling rls.feeling, mood rls.mood); INSERT INTO rls.uses VALUES (0, 0)");
        Assert.Equal("Active Other", await db.ExecuteScalarAsync<string>("SELECT feeling || ' ' || mood FROM rls.uses"));

        // A previous name that another value has now is that value
        var reused = Mood("feeling", new("Active", 0), new("Enabled", 1, ["Active"]));
        Assert.True(await pg.AlterEnumIfExistsAsync(reused));
        await db.ExecuteAsync("INSERT INTO rls.uses (feeling) VALUES (1)");
        Assert.Equal(["Active", "Enabled"], await db.QueryAsync<string>("SELECT feeling::text FROM rls.uses ORDER BY feeling"));

        // A declaration without numbers keeps them, also for a renamed value
        Assert.True(await pg.AlterEnumIfExistsAsync(new("feeling", [new("Active"), new("On", previousNames: ["Enabled"])], "rls")));
        await db.ExecuteAsync("DELETE FROM rls.uses; INSERT INTO rls.uses (feeling) VALUES (1)");
        Assert.Equal("On", await db.ExecuteScalarAsync<string>("SELECT feeling FROM rls.uses"));

        // The casts can be dropped
        Assert.True(await pg.AlterEnumIfExistsAsync(new("feeling", ["Active", "On"], "rls", hasCasts: false)));
        var stored = (await pg.GetEnumAsync("rls", "feeling"))!;
        Assert.Equal((false, null), (stored.HasCasts, stored.NumberType));
        await Assert.ThrowsAnyAsync<DbException>(() => db.ExecuteAsync("INSERT INTO rls.uses (feeling) VALUES (1)"));
    }

    [Fact]
    public async Task Types_shared_with_other_tables_are_changed_only_when_asked_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        var pg = db.PostgreSql();
        await pg.CreateDomainIfNotExistsAsync("rls", "code", "text", "VALUE <> ''");
        var check = (await pg.GetDomainAsync("rls", "code"))!.Check;
        var table = TypeTable(new DmPostgreSqlEnum("mood", ["Bad"]), new DmPostgreSqlDomain("code", "text", "length(VALUE) = 1"));

        // A filter also counts for what is committed beforehand, but a missing table is created completely
        var result = await db.ReconcileTableAsync(table, DmReconcileElements.Indexes);
        Assert.True(result.TableCreated);
        Assert.Contains(result.Drift, d => d.Name == "code");
        Assert.Equal(check, (await pg.GetDomainAsync("rls", "code"))!.Check);
        var more = TypeTable(new DmPostgreSqlEnum("mood", ["Bad", "Good"]), new DmPostgreSqlDomain("code", "text", "length(VALUE) = 1"));
        Assert.Empty((await db.ReconcileTableAsync(more, DmReconcileElements.Indexes)).ProviderElementChanges);
        Assert.Single((await pg.GetEnumAsync("rls", "mood"))!.Values);

        await db.ExecuteAsync("DROP TABLE rls.typed");
        Assert.True(await db.CreateTableIfNotExistsAsync(table));
        Assert.Equal(check, (await pg.GetDomainAsync("rls", "code"))!.Check);
        await db.ExecuteAsync("DROP TABLE rls.typed");
        Assert.True((await db.ReconcileTableAsync(table, applySafeAlterations: true)).TableCreated);
        Assert.NotEqual(check, (await pg.GetDomainAsync("rls", "code"))!.Check);
    }

    [Fact]
    public async Task A_renamed_type_of_another_ledger_replaces_older_models_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        await db.ExecuteAsync("DROP SCHEMA IF EXISTS rls_a CASCADE; DROP SCHEMA IF EXISTS rls_b CASCADE");
        async Task<DmMigrationResult> MigrateAsync(string schema, DmPostgreSqlEnum mood)
        {
            var table = new DmTable(
                schema,
                "typed",
                [
                    new DmColumn(schema, "typed", "id", typeof(int), isPrimaryKey: true),
                    new DmColumn(schema, "typed", "mood", typeof(string), new() { [DbProviderType.PostgreSql] = "rls.mood" }),
                ]
            )
            {
                ProviderElements = [mood],
            };
            return await new DmMigrator(new DmMigrationOptions { SchemaName = schema }).AddTable(table).MigrateAsync(db);
        }

        var older = new DmPostgreSqlEnum("mood", ["Bad", "Sent"], "rls");
        var newer = new DmPostgreSqlEnum("mood", [new("Bad"), new("Shipped", previousNames: ["Sent"])], "rls");
        foreach (var mood in new[] { older, newer })
        {
            Assert.True((await MigrateAsync("rls_a", mood)).IsComplete);
            Assert.True((await MigrateAsync("rls_b", mood)).IsComplete);
        }

        Assert.Single((await MigrateAsync("rls_a", older)).Superseded);
        Assert.Single((await MigrateAsync("rls_b", older)).Superseded);
        Assert.Equal(["Bad", "Shipped"], (await db.PostgreSql().GetEnumAsync("rls", "mood"))!.Values.Select(v => v.Label));
        await db.ExecuteAsync("DROP SCHEMA rls_a CASCADE; DROP SCHEMA rls_b CASCADE");
    }

    [Fact]
    public async Task Types_can_be_created_on_a_closed_connection_Async()
    {
        using var db = await OpenPolicyDatabaseAsync();
        db.Close();
        Assert.True(await db.PostgreSql().CreateEnumIfNotExistsAsync("rls", "mood", ["Bad"]));
        Assert.True((await db.ReconcileTableAsync(TypeTable(new("mood", ["Bad", "Good"]), new("code", "text")))).TableCreated);
        Assert.Equal(ConnectionState.Closed, db.State);
    }

    private static DmTable TypeTable(DmPostgreSqlEnum mood, DmPostgreSqlDomain code) =>
        new(
            "rls",
            "typed",
            [
                new DmColumn("rls", "typed", "id", typeof(int), isPrimaryKey: true),
                new DmColumn("rls", "typed", "mood", typeof(string), new() { [DbProviderType.PostgreSql] = "mood" }),
                new DmColumn("rls", "typed", "code", typeof(string), new() { [DbProviderType.PostgreSql] = "code" }),
            ]
        )
        {
            ProviderElements = [mood, code],
        };

    [DmTable("rls", "typed_orders")]
    [DmPostgreSqlExtension("citext")]
    [DmPostgreSqlDomain("type_email", "text", Check = "VALUE LIKE '%@%'")]
    [DmIndex(false, ["status"], indexName: "ix_typed_orders_open", Condition = "status = 'Pending'")]
    public class TypedOrder
    {
        [DmColumn("id", isPrimaryKey: true)]
        public int Id { get; set; }

        [DmColumn("status", defaultExpression: "'Pending'")]
        public TypeStatus Status { get; set; }

        [DmColumn("small", isNullable: true)]
        public TypeSmall? Small { get; set; }

        [DmColumn("color", isNullable: true)]
        public TypeColor Color { get; set; }

        [DmColumn("email", providerDataType: "{postgresql:type_email}")]
        public string Email { get; set; } = string.Empty;

        [DmColumn("name", providerDataType: "{postgresql:citext}")]
        public string Name { get; set; } = string.Empty;
    }

    [DmPostgreSqlEnum("type_status")]
    public enum TypeStatus
    {
        Shipped = 3,
        Pending = 1,
    }

    [DmPostgreSqlEnum("type_small")]
    public enum TypeSmall : byte
    {
        A,
        B,
    }

    [DmPostgreSqlEnum("type_color", SchemaName = "rls")]
    public enum TypeColor : long
    {
        Red = -1,
        Green = 5,
    }

    public enum TypeSigned : sbyte
    {
        Low = -5,
    }

    public enum TypeUnsigned : uint
    {
        A,
    }

    [Flags]
    public enum TypeFlags
    {
        A = 1,
        B = 2,
    }

    public enum TypeTwice
    {
        A = 1,
        B = 1,
    }

    public enum TypeColorWithoutAttribute
    {
        A,
    }
}
