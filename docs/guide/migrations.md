# Migrations

`DmMigrator` updates your database tables to match your C# models. You usually run it once, when your application starts.

```csharp
using MJCZone.DapperMatic.Migrations;

var migrator = new DmMigrator()
    .AddTable<Customer>()
    .AddTable<Order>()
    .AddTable<OrderLine>();

await using var connection = new NpgsqlConnection(connectionString);
var result = await migrator.MigrateAsync(connection);
```

The migrator is part of the `MJCZone.DapperMatic` package. It works with every supported database.

## What the migrator changes

The migrator compares each model with its table and makes these changes:

- It creates missing tables, columns, indexes and constraints.
- It renames tables, columns, indexes and constraints when the model [declares the old name](#renaming-tables-and-columns).
- It makes [safe changes to existing columns](#changing-existing-columns), such as increasing a length.
- It [replaces an index](#changing-an-index) when you change it in the model.
- It [updates a generated column](#changing-a-generated-column) when you change its expression in the model.
- It drops what you [declare as dropped](#dropping-columns-constraints-indexes-and-tables).
- It creates and updates the [triggers](./triggers) on your models.
- It creates and updates the [views, functions and sequences that you register](#views-functions-and-sequences).
- It creates and updates the [row-level security policies and permissions on your models](./row-level-security#policies-on-models). On MySQL and MariaDB, filtered views take the place of policies.

It does not do the following:

- **It does not drop anything that you only remove from a model.** The column, index or constraint stays in the database until you [declare it as dropped](#dropping-columns-constraints-indexes-and-tables).
- **It does not change your data.** Write your own code to fill a new column, split a column or insert seed data. Run that code after `MigrateAsync`.
- **It does not touch views, functions and sequences that you do not register.** They can still [stop a change, or stop working after it](#views-triggers-functions-and-procedures).
- **It does not change a collation**, unless you [turn that on](#changing-a-collation).

This comparison is called *reconciliation*. You can also reconcile a single table without the migrator. See [Reconciliation Methods](./extension-methods/reconciliation-methods) for the full rules.

## Registering tables

Register each model with the migrator before you run it:

```csharp
// A class
migrator.AddTable<Customer>();

// A DmTable that you built in code
migrator.AddTable(customersTable);

// Every class in an assembly that has the [DmTable] attribute
migrator.AddTablesFromAssembly(typeof(Program).Assembly);

// Only some of those classes
migrator.AddTablesFromAssembly(typeof(Program).Assembly, t => t.Namespace == "Shop.Data");
```

You can register tables in any order. The migrator adds foreign keys last, so two tables can also reference each other.

You cannot register two models for the same table.

If you publish a trimmed application, use `AddTable<T>()`. Trimming can remove classes that an assembly scan would otherwise find.

## Views, functions and sequences

The migrator can also manage your views, functions and sequences. Describe them [with classes](./data-annotations#dmviewattribute) and register them:

```csharp
var migrator = new DmMigrator()
    .AddTable<Customer>()
    .AddView<ActiveCustomer>()
    .AddFunction<FullName>()
    .AddSequence<InvoiceNumbers>()
    .AddMaterializedView<CustomerTotal>(); // only PostgreSQL has these
```

You can also pass a `DmView`, a `DmSequence`, or a function such as `DmPostgreSqlFunction`. To register every class in an assembly that describes one of these, use `AddObjectsFromAssembly`. For tables, `AddTablesFromAssembly` stays the method to use.

On each run, the migrator creates what is missing and updates what you changed in your code. As for tables, it saves a fingerprint and does nothing if the fingerprint is the same.

The order in which you register them does not matter. The migrator works in this order:

1. Sequences and functions, because tables can use them
2. Tables
3. Functions that use a new table, views and materialized views, in the order in which they need each other
4. Policies and triggers

### When a column changes under a view

PostgreSQL refuses to change or drop a column that a view uses. If all the views that use it are registered, the migrator drops them, changes the column, and creates them again. Their outcome is `Recreated`. Views that use only other columns of the table stay as they are.

- **If a view that you did not register also uses the column, nothing is dropped.** The change is `Blocked`, as before.
- **If a view cannot be created again, the run fails and nothing changes.** For example, the view still reads a column that you dropped.
- **The new view keeps what your code does not describe:** its owner, permissions, comments, options, defaults, triggers and rules. The user who runs the migrator must be allowed to give the view to its owner.
- **A materialized view runs its query again.** This can take a while.

The other databases do not refuse the change. If you rename or drop a column that a view uses, change the SQL of the view in the same release.

### What a database does not have

- A function for another database is ignored, and so is a materialized view on SQL Server, MySQL, MariaDB and SQLite.
- A sequence on MySQL or SQLite gets the outcome `NotSupported`. This is not an error.

### Checking what happened

`result.Objects` has an entry for each one, with its `State`, its `Outcome` and, if the database refused it, the reason in `Blocked`:

| Outcome | Meaning |
|---------|---------|
| `Unchanged` | Your code has not changed. |
| `Created`, `Updated` | The migrator created or changed it. |
| `Recreated` | The view had to be dropped for a change to something that it uses, and was created again. |
| `NotSupported` | The database cannot have it. |
| `Pending` | The database refused it. The old one stays, and the next run tries again. |
| `Superseded` | A newer version of the application changed it. The migrator left it alone. |

`Superseded` protects you when the old and new versions of your application run at the same time: the old version does not put the old view back. For the same reason, going back to an earlier definition does nothing by itself. Run the migrator once with `force: true`.

### Dropping

If you only stop registering a view, it stays in the database. Declare it as dropped:

```csharp
var migrator = new DmMigrator()
    .DropView("app", "old_customers")
    .DropFunction("app", "old_total")
    .DropSequence("app", "old_numbers")
    .DropMaterializedView("app", "old_totals");
```

As for tables, each one is dropped once. If something still uses it, the next run tries again. To drop another one with the same name later, use a [hook](#dropping-and-creating-a-view-around-a-run). Do not [reuse the name](#dropping-columns-constraints-indexes-and-tables) while an older version of your application can still run. `result.ObjectDrops` lists what happened. On PostgreSQL, name the types of the parameters if several functions have the name: `DropFunction("app", "total(integer)")`.

## How the migrator detects changes

Comparing a model with its table takes several database queries. To avoid that work on every start, the migrator remembers which models it has already applied.

It does this with a *fingerprint*, which is a SHA-256 hash of the model. After the migrator updates a table, it saves the model's fingerprint in a table named `dm_table_state`. This table is called the *ledger*.

On each run, the migrator reads the ledger and compares fingerprints:

- If no model has changed, the migrator stops there. It does not inspect your tables.
- If a model has changed, or has no saved fingerprint, the migrator compares that model with its table.

You do not need a special first step for an existing database. On the first run the ledger is empty, so the migrator checks every table.

### Changes made outside the migrator

A fingerprint describes the model, not the table. If someone drops an index by hand, the model is still the same, so the migrator does not notice.

To check every table regardless of its fingerprint, use `force`:

```csharp
await migrator.MigrateAsync(connection, force: true);
```

To check only one table, delete its row from the ledger. The migrator then treats the table as new and checks it on the next run:

```csharp
await connection.ExecuteAsync(
    "DELETE FROM dm_table_state WHERE table_key = @key",
    new { key = "public.customers" });
```

The key is the schema name and table name in lowercase. On SQL Server, the default schema gives `dbo.customers`. SQLite, MySQL and MariaDB do not use a schema name, so the key is `customers`.

::: warning
Only force a run from the current version of your application. A forced run from an older version can add back columns that a newer version renamed or dropped.
:::

### Models configured in code

If you use `DmTableFactory.Configure`, make sure it produces the same model in every instance of your application. If two instances produce different models, each one sees the other's fingerprint as a change.

## Changing existing columns

By default, the migrator changes an existing column only when the change cannot lose data:

- The model has a greater length.
- The model has a greater decimal precision, and no digits are lost.
- The model allows nulls and the column does not.

The migrator reports any other difference as [drift](./extension-methods/reconciliation-methods#drift) and does not change the column. See [Safe column alterations](./extension-methods/reconciliation-methods#safe-column-alterations) for details.

To leave all existing columns unchanged, set `ApplySafeAlterations` to `false`:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions { ApplySafeAlterations = false });
```

If you turn the option on again later, run the migrator once with `force: true`. Otherwise, it skips tables whose models have not changed, and their columns stay as they are.

## Renaming tables and columns

To rename a table or column, change the name in the model and put the old name in `PreviousNames`:

```csharp
[DmColumn("email_address", length: 320, PreviousNames = new[] { "email" })]
public string EmailAddress { get; set; } = default!;
```

Without `PreviousNames`, the migrator adds a new, empty column and leaves the old one in place. See [Renames](./extension-methods/reconciliation-methods#renames) for the full rules.

### When the rename happens

A rename is part of a normal `MigrateAsync` run. You do not call a different method or set an option. The migrator renames the column on the first run that uses the new model. The data stays in the column.

This matters when you replace a running application gradually, because the old and new versions then share one database for a while. For example, you rename `email` to `email_address` and deploy to three servers:

1. The new version starts on server 1 and calls `MigrateAsync`. The migrator renames the column **immediately**.
2. Servers 2 and 3 still run the old version. Their queries use `email`, which no longer exists. **Those queries fail** until you deploy the new version there.
3. Server 2 restarts before you deploy to it. The old version calls `MigrateAsync`, and its model still contains `email`. The migrator recognizes that this model is out of date. It skips the table and logs a warning.

Without the check in step 3, the old version would add an empty `email` column. The migrator can do this check because the ledger keeps the fingerprint of every model that the table has had, in order, and each rename and drop. A rename, a drop or a changed PostgreSQL policy makes all the earlier models out of date, even if an instance is several versions behind. The outcome for a skipped table is `Superseded`.

The ledger keeps the last 50 models of each table. DapperMatic 0.3.1 and earlier saved only the model just before a rename, so the migrator does not recognize older ones from that time.

The check works only if the old version also used the migrator.

### Renaming without downtime

If the old version must keep working during the deployment, do not use `PreviousNames`. Replace the column in steps instead:

1. Add the new column. Release a version that writes to both columns and reads from the old one.
2. Copy the existing data to the new column.
3. Release a version that uses only the new column.
4. In a later release, [drop the old column](#dropping-columns-constraints-indexes-and-tables).

## Changing an index

Change the index in your model, for example by adding a column or a condition, and keep its name. On the next run, the migrator replaces the index in the database.

- **If the database refuses the new index, the old one stays.** The migrator lists the reason in `Blocked`, and the table becomes `Pending`. For example, a unique index is refused if two rows have the same value.
- **The database builds the new index during the run.** On a large table, this can take a while and block writes. On PostgreSQL, you can [build a new index beforehand without blocking writes](./extension-methods/index-methods#building-an-index-without-blocking-writes).
- **The migrator does not replace an index that a model cannot describe**, such as an XML index on SQL Server. It reports the difference as drift.
- **It does not replace a special index with an ordinary one.** For example, if PostgreSQL has a GIN index and the model has a `[DmIndex]` with the same name, the migrator reports drift. To manage such an index with your model, use the [attribute for that database](./data-annotations#indexes-for-one-database).
- **It does not replace a unique index that a foreign key in another table needs**, if the foreign key could not use the new one. PostgreSQL and SQL Server refuse every change to such an index. Drop the foreign key first, and create it again afterwards.
- **It also replaces an index that someone changed in the database.** When the migrator checks a table, it compares each index with the model. If you added a condition or included columns by hand, add them to the model too.

If an instance of the previous version restarts after the change, it does not put the old index back. Its outcome is `Superseded`. To go back to the old index, run the old model once with `force: true`.

To replace indexes yourself, set `ReplaceIndexes` to `false`. The migrator then reports the difference as drift:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions { ReplaceIndexes = false });
```

### Indexes that a database does not support

[Not every database supports](./extension-methods/index-methods#what-each-database-supports) expressions, conditions and included columns in an index. This does not stop the migration, and the table does not become `Pending`:

- If the index is still correct without the part, the migrator creates it without that part, and lists it in `ReducedIndexes`.
- Otherwise, the migrator does not create the index. It lists it in `Blocked`, with `Unsupported` set to `true`.

The migrator writes a message to the [log](#logging) for each of these indexes when it checks the table. To turn off these messages, set `LogUnsupportedIndexes` to `false`.

## Changing a generated column

Change the expression of a [generated column](./data-annotations#generated-columns) in your model. On the next run, the migrator changes it in the database.

- **The database calculates the stored values again.** On a large table, this can take a while and block the table.
- **On some databases, the column moves to the end of the table.** See [how each database makes the change](./extension-methods/column-methods#altergeneratedcolumnifexistsasync).
- **If the database refuses the new expression, the old one stays.** The migrator lists the reason in `Blocked`, and the table becomes `Pending`. For example, PostgreSQL can refuse if a view uses the column.
- **The migrator does not turn an ordinary column into a generated one, or the other way round.** It reports the difference as drift. To make this change, declare the old column as dropped and add the new one with another name.
- **A column whose values are stored stays stored.** If you remove `isStored` from the model, nothing changes.

If an instance of the previous version restarts after the change, it does not put the old expression back. Its outcome is `Superseded`.

To change expressions yourself, set `UpdateGeneratedColumns` to `false`. The migrator then reports the difference as drift:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions { UpdateGeneratedColumns = false });
```

## Changing a collation

If you change the [collation](./data-annotations#collations) of a column in your model, the migrator reports the difference as drift, and does not change the column. To let the migrator change it, set `UpdateCollations` to `true`:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions { UpdateCollations = true });
```

This is off by default for two reasons. Your queries can find other rows afterwards. And the database builds the indexes that use the column again, which can take a while and block a large table.

- **If the database refuses the change, the old collation stays.** The migrator lists the reason in `Blocked`, and the table becomes `Pending`. See [when each database refuses it](./extension-methods/column-methods#altercolumncollationifexistsasync).
- **If you remove the collation from the model, nothing changes.** To go back to the default collation, name it.

If you turn on `UpdateCollations` later, the migrator does not look at tables whose model did not change. Run `MigrateAsync(connection, force: true)` once.

If an instance of the previous version restarts after the change, it does not put the old collation back. Its outcome is `Superseded`.

## Changing a comment

If you change the [comment](./data-annotations#comments) of a table or a column in your model, the migrator changes it in the database. If you remove it from the model, the comment in the database stays. To remove it there too, use an empty text.

To change comments yourself, set `UpdateComments` to `false`. The migrator then reports the difference as drift.

## Dropping columns, constraints, indexes and tables

If you remove a property from a model, the migrator leaves the column in the database. To drop the column, declare it:

```csharp
[DmTable("app", "customers")]
[DmDroppedColumns("fax", "legacy_code")]
[DmDroppedConstraints("ck_customers_age")]
[DmDroppedIndexes("ix_customers_city")]
public class Customer
{
    // ...
}
```

Use the names in the database. On the next run, the migrator drops these elements if they exist. On a new database, the attributes do nothing.

::: danger
Dropping a column or table deletes its data. The migrator does not make a copy.
:::

If you build your models in code, set `DroppedColumns`, `DroppedConstraints` and `DroppedIndexes` on the `DmTable`.

To drop a table, delete its class and declare the table on the migrator:

```csharp
var migrator = new DmMigrator()
    .AddTablesFromAssembly(typeof(Program).Assembly)
    .DropTable("app", "old_orders");
```

The migrator drops a table once and saves this in the ledger. If you create a table with the same name later, the migrator does not drop it, even with `force: true`. To drop that one too, call `DropTableIfExistsAsync` in a [hook](#dropping-and-creating-a-view-around-a-run).

::: danger Do not reuse the name of something you dropped
Give a new table, view or function a name that no earlier version declared as dropped. Otherwise, an older version of your application that is still running can **drop your new table, with its data**.

This happens in a database or schema that the new version migrated first, such as one for a new tenant. The ledger there does not know about the old drop, so the older version does it.

If you must reuse a name, first stop every instance that runs an older version, and do not go back to one.
:::

You can delete a declaration when every one of your databases has been migrated. Until then, keep it.

### Rules

- **A column takes its indexes and constraints with it.** This includes an index or unique constraint that also uses other columns, and an index that uses the column only in its condition, in an expression or as an included column. The result lists each one.
- **On MySQL and MariaDB, a refused drop can be partly done.** These databases cannot undo a schema change. If the database refuses to drop a column, its indexes and constraints may already be gone. The result lists them in `Dropped`.
- **A check constraint that also uses another column blocks the drop.** Add the constraint to `DmDroppedConstraints` too.
- **The migrator does not drop a primary key**, or a column that is part of one.
- **You cannot declare something as dropped and also keep it.** If the name is still in the model, or in `PreviousNames`, the migrator throws an exception and changes nothing.
- **To change a check constraint**, give the new one a new name and declare the old name as dropped.
- **Only SQL Server stores the name of a default.** On the other databases, use the name `df_{table}_{column}`, such as `df_customers_status`.

If something still uses a column or table, the migrator does not drop it. It reports the reason and tries again on the next run:

| Database | What stops a drop |
|----------|-------------------|
| All | A foreign key in another table. |
| PostgreSQL | A view, or another object that depends on the column or table. |
| SQL Server | For a column, everything in [Changing a column](#changing-a-column), and statistics that you created. For a table, a security policy that protects other tables too, or a view or function created `WITH SCHEMABINDING`. |
| MySQL, MariaDB | Nothing else. A view that uses the column or table fails when you query it. |
| SQLite | For a column, a trigger on the same table that uses it. Views, and triggers on other tables, fail when you use them. |

A view that you [registered](#views-functions-and-sequences) does not stop a drop: the migrator creates it again afterwards. If the view no longer uses the column, change it in the same release.

#### Dropping or renaming a column that a trigger uses

On SQL Server, MySQL and MariaDB, the database lets you drop or rename a column that a trigger uses. After that, every write that runs the trigger fails. The migrator therefore looks at the triggers first. If a trigger that is not in your model names the column, it does not make the change, and lists the trigger in `Blocked`. Change or drop the trigger, or [declare it on your model](./triggers).

The migrator looks only at the triggers of the table itself. It does not find a trigger on another table that uses the column.

### When to drop

The migrator drops a column on the first run of the new version. During a gradual deployment, the old version is still running, and its queries for that column fail. To prevent this, use two releases:

1. Remove the property from the model and stop using the column. If the column does not allow nulls and has no default, make the property nullable in this release and remove it in the next one. Otherwise, inserts fail.
2. When no server runs the old version, release a version that declares the column as dropped.

If an instance of the previous version restarts after the drop, it does not add the column or table back. The migrator recognizes that its model is out of date, as it does [for renames](#when-the-rename-happens), and the outcome is `Superseded`. For the same reason, you cannot undo a drop by going back to the old model. Run the old model once with `force: true` to add the column again. The data is lost.

There is one exception. If the new version was the first to migrate a database or schema, the dropped table was never there, and the ledger knows no model of it. A previous version that runs there afterwards creates the table, and it stays. Drop it yourself when no older version runs any more.

### Turning drops off

Set `ApplyDrops` to `false`. For example, you can do this in production and drop columns yourself:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions { ApplyDrops = false });
```

If you turn the option on again later, run the migrator once with `force: true`. Otherwise, it skips tables whose models have not changed.

## Checking the result

`MigrateAsync` returns one entry for each registered table:

```csharp
var result = await migrator.MigrateAsync(connection);

foreach (var table in result.Reconciled)
{
    var changes = table.Reconciliation!;
    Console.WriteLine($"{table.State.TableKey}: {changes.Applied.Count} added, {changes.Altered.Count} altered");
}
```

Each entry has one of these outcomes:

| Outcome | Meaning |
|---------|---------|
| `Unchanged` | The model has not changed. The migrator skipped the table. |
| `Reconciled` | The migrator updated the table where necessary and saved the fingerprint. |
| `Pending` | The migrator could not make at least one change. It did not save the new fingerprint, so the next run checks the table again. |
| `Superseded` | A newer version of the application renamed or dropped this table or part of it. The migrator skipped the table. |

The result itself has these properties:

| Property | Contents |
|----------|----------|
| `Tables` | Every entry |
| `Reconciled`, `Pending`, `Superseded` | The entries with that outcome |
| `Objects`, `ObjectDrops` | The [views, functions and sequences](#views-functions-and-sequences) that you registered, or declared as dropped |
| `TableDrops` | The tables that you [declared as dropped](#dropping-columns-constraints-indexes-and-tables) |
| `IsComplete` | `true` if nothing is `Pending`, and nothing that you declared as dropped is blocked |
| `LedgerCreated` | `true` if this run created the ledger |
| `LockTaken` | `false` if no model had changed, so that the run did not need the lock |

`Reconciliation` has the same contents as the result of [`ReconcileTableAsync`](./extension-methods/reconciliation-methods#what-a-plan-and-a-result-contain).

### When the migrator cannot make a change

Sometimes the database refuses a change. For example, PostgreSQL does not let you change the type of a column that a view uses. The migrator then does the following:

1. It lists the change in `Blocked`, with the reason from the database.
2. It makes the other changes to the table.
3. It gives the table the outcome `Pending`.

The migrator does **not** save the new fingerprint as the current one, and it does not store the reason. `model_hash` still contains the fingerprint from the last complete update, or `pending` if no update was complete yet. The next time you call `MigrateAsync`, the fingerprints still differ, so the migrator checks the table again. This continues until you remove the cause. The migrator does not retry in the background.

```csharp
foreach (var table in result.Pending)
{
    foreach (var blocked in table.Reconciliation!.Blocked)
    {
        Console.WriteLine($"{table.State.TableKey}: {blocked}");
    }
}
```

For a table that you declared with `DropTable`, read `result.TableDrops`. Its `Blocked` property contains the reason.

To treat a blocked change as an error, set `ThrowOnBlocked` to `true`. The migrator saves the changes that succeeded, and then throws a `DmMigrationException`. The exception's `Result` property contains the same result object.

There is one exception. If the database server does not support a feature at all, the table does not become `Pending`. For example, MySQL versions before 8.0.16 do not support check constraints. The migrator still lists the constraint in `Blocked`, with `Unsupported` set to `true`.

A policy, filtered view or permission that cannot be applied is always an error. The run stops, and PostgreSQL and SQL Server roll it back, because a table without its policy could show rows to the wrong users.

### Previewing a run

`GetPlanAsync` tells you which tables a run would check. It does not change the database.

```csharp
var plan = await migrator.GetPlanAsync(connection);

foreach (var table in plan.ChangedTables)
{
    Console.WriteLine($"{table.TableKey}: {table.Status}");
}
```

Each table has a `Status`:

| Status | Meaning |
|--------|---------|
| `Unchanged` | The model has not changed since the last run. |
| `ModelChanged` | The model has changed. `RecordedFingerprint` and `Fingerprint` are the old and the new hash. |
| `NotRecorded` | The ledger has no fingerprint for this table yet. |
| `Superseded` | A newer version of the application renamed or dropped this table or part of it. `SupersededBy` tells you what. |
| `Forced` | You passed `force: true`, so the run checks the table although its model has not changed. |

`plan.HasChanges` is `true` if a run would do anything.

`plan.TablesToDrop` lists the tables that you declared with `DropTable` and that no run has dropped yet. `plan.Objects` and `plan.ObjectsToDrop` do the same for views, functions and sequences.

The plan lists tables, not individual changes. To see the changes for one table, use [`GetTableReconciliationPlanAsync`](./extension-methods/reconciliation-methods#gettablereconciliationplanasync).

### Logging

Set the `Log` option to receive a message for each step. This example sends the messages to an `ILogger`:

```csharp
var options = new DmMigrationOptions
{
    Log = e => logger.Log(
        e.Level switch
        {
            DmMigrationEventLevel.Debug => LogLevel.Debug,
            DmMigrationEventLevel.Warning => LogLevel.Warning,
            _ => LogLevel.Information,
        },
        "{Message}",
        e.Message),
};
```

## PostgreSQL enums, domains and extensions

The migrator creates and changes the [enum types, domains and extensions](./data-annotations#enums-on-postgresql) on your models. It creates missing extensions, types and enum values first, in a transaction of their own, because PostgreSQL cannot use a new enum value before it is committed. If the run then fails, they stay. The next run uses them.

If you share the connections of an `NpgsqlDataSource`, open a new connection after the run. An open connection does not know types that another connection created.

## Views, triggers, functions and procedures

This section is about what you do not register with the migrator or declare on a model. Such views, triggers, functions and procedures can affect a migration in two ways: the database refuses the change, or the change succeeds and the object stops working. To avoid both, [register your views](#views-functions-and-sequences) and [declare your triggers](./triggers).

### Changing a column

| Database | What happens |
|----------|--------------|
| PostgreSQL | The database refuses to change the type of a column that is used by a view, a materialized view, a row-level security policy, or a trigger declared with `UPDATE OF` that column, or whose condition uses it. The table becomes `Pending`. A policy that is [on the model](./row-level-security#policies-on-your-models) does not block the change. |
| SQL Server | The database refuses to change a column that is used by a computed column, a security policy, the filter of an index, or a view or function created `WITH SCHEMABINDING`. The table becomes `Pending`. A policy in your models does not block the change: the migrator drops it and creates it again. Other views keep the old column length until you run `sp_refreshview`. |
| MySQL, MariaDB | Views, triggers and procedures do not block the change. |
| SQLite | Views and triggers do not block the change. |

::: warning SQL Server permissions
If the migrator's user is a member of `db_owner`, you do not need to do anything. A user with fewer permissions, such as a member of `db_ddladmin`, can change tables but cannot see which objects use them. If one of these objects then blocks a change, the whole run fails with an exception, and nothing changes. To prevent this, grant the user `VIEW DEFINITION` on the database, and `SELECT` on `sys.sql_expression_dependencies`. Members of `db_datareader` already have the second permission.
:::

### Renaming a column

| Database | What happens |
|----------|--------------|
| PostgreSQL | Views, policies and trigger definitions follow the new name. Function and procedure bodies do not, and fail when you call them. |
| SQL Server | Views, triggers, functions and procedures keep the old name, and fail when you use them. If a computed column, a security policy, the filter of an index, or an object created `WITH SCHEMABINDING` uses the column, the database refuses the rename and the table becomes `Pending`. A policy in your models does not block the rename. A computed column itself cannot get another name: declare the old name as dropped, and the migrator adds the column with the new name. |
| MySQL, MariaDB | Views, triggers and procedures keep the old name, and fail when you use them. If a generated column uses the column, MySQL refuses the rename and the table becomes `Pending`. MariaDB changes the name in the expression too. |
| SQLite | Views and triggers follow the new name. A view column without an alias also gets the new name, so queries that read `email` from the view fail. |

### Dropping and creating a view around a run

If you do not register a view, you can use hooks. The solution is the same in each case: drop the object before the change, and create it again afterwards. `BeforeChanges` runs your code before the first change. `AfterChanges` runs it after the last change.

```csharp
var migrator = new DmMigrator()
    .AddTable<Customer>()
    .BeforeChanges<Customer>(hook =>
        hook.Connection.DropViewIfExistsAsync(
            hook.SchemaName, "active_customers", hook.Transaction))
    .AfterChanges<Customer>(hook =>
        hook.Connection.CreateViewIfNotExistsAsync(
            hook.SchemaName,
            "active_customers",
            "SELECT id, email FROM customers WHERE status = 'active'",
            hook.Transaction));

await migrator.MigrateAsync(connection);
```

These hooks run only when the migrator checks the `customers` table. If the model has not changed, they do not run.

Always pass `hook.Transaction`. The hook then belongs to the migrator's transaction, and other connections do not see the change until the run commits.

DapperMatic has no methods for procedures. Use `hook.ExecuteAsync` to run your own SQL:

```csharp
migrator.AfterChanges<Customer>(hook =>
    hook.ExecuteAsync(
        """
        CREATE OR ALTER PROCEDURE clean_customers AS
        DELETE FROM customers WHERE status = 'closed'
        """));
```

`CreateViewIfNotExistsAsync` cannot create a view `WITH SCHEMABINDING`. Use `hook.ExecuteAsync` for these views too.

#### Running a hook for every table

Leave out the type to run a hook for each table that the migrator checks. Use the table name to decide what to do:

```csharp
migrator.BeforeChanges(async hook =>
{
    if (hook.SchemaName == "sales" && hook.TableName == "orders")
    {
        await hook.Connection.DropViewIfExistsAsync(
            hook.SchemaName, "open_orders", hook.Transaction);
    }
});
```

If you register a table as a `DmTable`, use this form, because the table has no class.

#### What a hook receives

| Property | Contents |
|----------|----------|
| `Connection` | The migrator's open connection. |
| `Transaction` | The run's transaction. `null` on MySQL and MariaDB. |
| `ProviderType` | The database type. |
| `SchemaName`, `TableName` | The table that the migrator checks. `SchemaName` is `null` for the default schema. |
| `Table`, `ModelType` | The model, and its class. `ModelType` is `null` if you registered a `DmTable`. |
| `Reconciliation` | What the migrator changed in the table. `null` in `BeforeChanges`. |
| `CancellationToken` | The token that you passed to the migrator. |

#### When hooks run

1. The migrator takes the lock and finds the tables to check.
2. All `BeforeChanges` hooks run, in the order that you added them.
3. The migrator changes all the tables.
4. All `AfterChanges` hooks run, in the order that you added them.
5. The migrator updates the ledger and commits.

A table is checked when its model has changed, when it is still `Pending`, or when you pass `force: true`. `GetPlanAsync` does not run hooks.

Note these points:

- **A hook can run more than once.** The migrator runs hooks again after a deadlock, and on every run while a table is `Pending`. Use `IfExists` and `IfNotExists` methods.
- **If a hook throws an exception, the run fails.** PostgreSQL, SQL Server and SQLite roll back everything, including your hooks' changes. MySQL and MariaDB do not roll back, so a dropped view stays dropped until the next successful run creates it.
- **A change to the view's SQL alone does not run the hooks.** The migrator compares only what you registered. Register the view, or run the migrator once with `force: true`.
- **If you rename a column**, update the view's SQL in the same release.
- **If a view uses two tables**, add the hooks for both, because either table can change alone.

## Transactions and failures

What happens after a failure depends on the database:

| Database | Behavior |
|----------|----------|
| PostgreSQL, SQL Server, SQLite | The run uses one transaction. If it fails, the database rolls back every change. |
| MySQL, MariaDB | The server commits each schema change immediately. If the run fails, earlier changes remain. The next run continues with the unfinished tables. |

Do not start a transaction on the connection before you call `MigrateAsync`. If the connection is closed, the migrator opens it and closes it again.

### SQLite foreign keys

SQLite must rebuild a table to make most schema changes. To do this safely, the migrator turns off foreign key enforcement during the run and restores your setting afterwards.

If enforcement was on, the migrator checks the foreign keys of the updated tables before it commits. If existing rows violate a foreign key, the run fails and nothing changes.

## Running several instances

You can start several instances of your application at the same time. The migrator uses a database lock, so only one instance changes the tables. The others wait. When they get the lock, they read the ledger again and usually find nothing to do.

An instance waits up to 30 seconds for the lock, and then throws a `TimeoutException`. On SQLite, the driver throws its own "database is locked" exception instead. If your migrations can take longer than that, increase `LockTimeout`. Use the same value in every instance:

```csharp
var migrator = new DmMigrator(new DmMigrationOptions
{
    LockTimeout = TimeSpan.FromMinutes(5),
});
```

If an instance crashes, the database releases its lock when the connection closes.

| Database | Lock |
|----------|------|
| PostgreSQL | `pg_try_advisory_xact_lock` |
| SQL Server | `sp_getapplock` |
| MySQL, MariaDB | `GET_LOCK` |
| SQLite | The write transaction |

Runs that use different ledgers do not wait for each other. Their schema changes can occasionally deadlock. If the database stops a run because of a deadlock, the migrator tries again up to three times. You can change this number with `DeadlockRetries`.

::: info SQL Server isolation level
On SQL Server, the migrator uses the `READ UNCOMMITTED` isolation level for its transaction. This prevents deadlocks between runs in different schemas. The migrator restores the connection's isolation level afterwards.
:::

## Using one schema per tenant

If each tenant has its own schema, use `MigrateSchemasAsync` to update all of them. This requires PostgreSQL or SQL Server.

First, declare which models all tenants share. Do this once, at startup:

```csharp
DmSchemaLayout.Configure(layout => layout
    .SharedSchema("public")
    .Shared<Plan>()
    .Shared<Tenant>());
```

Then pass a connection factory and the list of schemas:

```csharp
var migrator = new DmMigrator().AddTablesFromAssembly(typeof(Order).Assembly);

string[] schemas = ["tenant_1", "tenant_2", "tenant_3"];

var result = await migrator.MigrateSchemasAsync(
    () => new NpgsqlConnection(connectionString),
    schemas,
    maxParallelism: 4);

foreach (var failed in result.Failed)
{
    logger.LogError(failed.Exception, "Schema {Schema} was not migrated", failed.SchemaName);
}
```

`result.Schemas` has an entry for each schema, with its `Result` or its `Exception`. `IsShared` is `true` for the shared schema. `result.Succeeded` is `true` if no schema failed.

In this example, the migrator creates the `Plan` and `Tenant` tables in `public`. It creates all other tables in each tenant's schema.

### Which schema each table goes to

`MigrateSchemasAsync` chooses the schema for each model. **It ignores a schema name that you set on the model**, for example in `[DmTable("billing", "invoices")]`:

| Model | Schema |
|-------|--------|
| Declared with `Shared` | The shared schema. If you did not call `SharedSchema`, the model's own schema. |
| Any other registered model | Every schema in the list, whether or not the model has its own schema name. |

This has two consequences:

- To keep a table in one fixed schema that is not the shared schema, do not register its model with this migrator. Use a second `DmMigrator` and call `MigrateAsync`, which does use the model's schema name.
- Two models with the same table name but different schema names conflict, because both would go to the same schema. The migration then fails for every schema in the list.

### How the schemas run

- The migrator updates the shared schema first. It then updates up to `maxParallelism` schemas at the same time.
- It creates any schema that does not exist.
- Views, functions and sequences follow the same rule as tables: those declared with `Shared` go to the shared schema, and all others to every schema in the list. Write `{schema}` before each name in their SQL. A view in a tenant's schema that uses a shared table blocks changes to the columns that it uses, because the run of the shared schema does not know it.
- Hooks run in each schema. `hook.SchemaName` is the schema that the migrator is updating. DapperMatic does not change your own SQL, so put the schema name before each table name. This includes the `SELECT` of a view: `$"SELECT id, email FROM {hook.SchemaName}.customers"`.
- Each schema has its own ledger, lock and transaction. If one schema fails, the others continue.
- A tenant can use the shared schema for its own tables. To allow this, include the shared schema in the list.

A tenant's table can have a foreign key to a shared table. You do not need to name the schema: the migrator uses the shared schema for shared tables and the tenant's schema for all others. The first time you add such a foreign key, plan for these effects:

- Adding a foreign key locks the shared table for a short time, so your application can wait for it.
- On SQL Server, runs that add or drop these foreign keys take turns, even if `maxParallelism` is higher. Otherwise they would deadlock. Each run can wait up to `LockTimeout` multiplied by `maxParallelism`. If your first run has many large tables, set a longer `LockTimeout`.
- You cannot drop a shared table while a tenant's table references it.

## Options

| Option | Default | Description |
|--------|---------|-------------|
| `ApplySafeAlterations` | `true` | Change existing columns when no data can be lost. |
| `ApplyDrops` | `true` | Drop what you declare as dropped. |
| `ReplaceIndexes` | `true` | Replace an index that differs from the model. |
| `UpdateGeneratedColumns` | `true` | Change a generated column whose expression differs from the model. |
| `UpdateCollations` | `false` | Change the collation of a column that differs from the model. |
| `UpdateComments` | `true` | Change the comment of a table or column that differs from the model. |
| `ThrowOnBlocked` | `false` | Throw an exception if any table is `Pending` after the run. |
| `AppliedBy` | `null` | A name to save with each updated table, such as the machine name. |
| `Log` | `null` | A callback that receives a message for each step. |
| `LogUnsupportedIndexes` | `true` | Log a message for each index that the database does not support. |
| `LogIgnoredProviderElements` | `true` | Name the attributes and indexes for other databases in the log messages. |
| `SchemaName` | The database's default schema | The schema that contains the ledger. |
| `TableStateTableName` | `dm_table_state` | The name of the ledger table. |
| `CreateLedgerIfMissing` | `true` | Create the ledger if it does not exist. If `false`, a missing ledger is an error. |
| `UseLock` | `true` | Allow only one instance to run at a time. Turn this off only if a single instance runs migrations. |
| `LockTimeout` | 30 seconds | How long to wait for the lock. |
| `LockName` | `null` | A custom lock name. By default, the name comes from the database and the ledger. |
| `DeadlockRetries` | `3` | How many times to try again after a deadlock. |

`SchemaName` and `TableStateTableName` can contain only letters, digits and underscores, and cannot start with a digit.

## Ledger columns

You do not need to edit the ledger, but you can read it to see when the migrator last updated each table.

| Column | Contents |
|--------|----------|
| `table_key` | The schema and table name in lowercase. For a view, function or sequence, the kind comes first, such as `view:public.active_customers`. This is the primary key. |
| `schema_name` | The schema name. |
| `table_name` | The table name. |
| `model_hash` | The fingerprint of the last model that the migrator applied, `pending` if there is none yet, or `dropped` for a table that the migrator dropped. |
| `rename_history` | The renames and drops that the migrator made to this table, and the fingerprints of its earlier models, as JSON. |
| `reconciled_at_utc` | When the migrator last wrote the row, in UTC. |
| `applied_by` | The value of the `AppliedBy` option. |
| `library_version` | The DapperMatic version that wrote the row. |
