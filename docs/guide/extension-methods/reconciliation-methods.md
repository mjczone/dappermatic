# Reconciliation Methods

*Reconciliation* compares a model with its table and adds what the table is missing: columns, indexes and constraints.

By default, reconciliation does not drop anything and does not change existing columns. If a column differs from the model, reconciliation reports the difference and leaves the column alone.

To reconcile many tables when your application starts, use the [migrator](../migrations). It calls these methods for you.

## Quick Navigation

- [Reconciling a table](#reconciling-a-table)
  - [ReconcileTableAsync](#reconciletableasync) - Add what the table is missing
- [Previewing the changes](#previewing-the-changes)
  - [GetTableReconciliationPlanAsync](#gettablereconciliationplanasync) - See the changes without making them
- [Drift](#drift) - Differences that reconciliation reports but does not change
- [Safe column alterations](#safe-column-alterations) - Change existing columns without losing data
- [Renames](#renames) - Rename tables, columns, indexes and constraints
- [Replacing indexes](#replacing-indexes) - Replace indexes that differ from the model
- [Updating generated columns](#updating-generated-columns) - Change expressions that differ from the model
- [Updating collations](#updating-collations) - Change collations that differ from the model
- [Updating comments](#updating-comments) - Change comments that differ from the model
- [Drops](#drops) - Drop columns, indexes and constraints
- [Blocked elements](#blocked-elements) - Changes that reconciliation could not make
- [Choosing what to reconcile](#choosing-what-to-reconcile) - Limit reconciliation to some kinds of element
- [Fingerprints](#fingerprints) - Skip tables whose models have not changed
- [Limits](#limits)

## Reconciling a table

### ReconcileTableAsync

```csharp
var result = await connection.ReconcileTableAsync<User>();

if (result.TableCreated)
{
    Console.WriteLine("Created the table.");
}

foreach (var addition in result.Applied)
{
    Console.WriteLine($"Added {addition}");
    // Added Column 'email'
    // Added Index 'ix_users_email'
}
```

If the table does not exist, reconciliation creates it with everything in the model. It also creates the schema if necessary.

If the table exists, reconciliation adds the missing elements in this order:

1. Columns
2. The primary key, if the table has none
3. Unique constraints
4. Check constraints
5. Default constraints
6. Indexes
7. Foreign keys
8. [Policies, filtered views and permissions](../row-level-security#policies-on-models)

You can run reconciliation as often as you like. If nothing has changed, it does nothing.

You can also pass a `DmTable` instead of a type:

```csharp
var table = DmTableFactory.GetTable(typeof(User));
var result = await connection.ReconcileTableAsync(table);
```

## Previewing the changes

### GetTableReconciliationPlanAsync

This method returns the changes that reconciliation would make. It does not change the database.

```csharp
var plan = await connection.GetTableReconciliationPlanAsync<User>();

if (!plan.HasChanges)
{
    logger.LogInformation("The table matches the model.");
    return;
}

foreach (var addition in plan.Additions)
{
    logger.LogInformation("Will add {Element}", addition);
}

await connection.ReconcileTableAsync<User>();
```

`Additions` lists every missing element. For more detail, use the typed lists, such as `MissingColumns`, `MissingIndexes` and `MissingUniqueConstraints`.

You cannot pass a plan to `ReconcileTableAsync`. It always compares the model with the current table, so it never uses an old plan.

### What a plan and a result contain

| In a plan | In a result | Contents |
|-----------|-------------|----------|
| `TableMissing` | `TableCreated` | Whether the table does not exist yet, or was created |
| `Additions` | `Applied` | Missing elements |
| `Alterations` | `Altered` | [Safe column alterations](#safe-column-alterations) |
| `Renames` | `Renamed` | [Renames](#renames) |
| `Drops` | `Dropped` | [Drops](#drops) |
| `IndexReplacements` | `ReplacedIndexes` | [Replaced indexes](#replacing-indexes) |
| `GeneratedColumnUpdates` | `UpdatedGeneratedColumns` | [Generated columns](#updating-generated-columns) with another expression |
| `CollationUpdates` | `UpdatedCollations` | Columns with another [collation](#updating-collations) |
| `CommentUpdates` | `UpdatedComments` | Changed [comments](#updating-comments) |
| `ProviderElementChanges` | `ProviderElementChanges` | Changes to what only one database has, such as policies |
| `ReducedIndexes` | `ReducedIndexes` | Indexes without a part that the database does not support |
| `IgnoredProviderElements`, `IgnoredIndexes` | `IgnoredProviderElements`, `IgnoredIndexes` | Elements of the model that are for another database |
| `Blocked` | `Blocked` | [Blocked elements](#blocked-elements) |
| `Drift` | `Drift` | [Drift](#drift) |
| `HasChanges` | `Changed` | Whether there is anything to change, or whether anything changed |
| `HasDrift` | `HasDrift` | Whether there is drift |

## Drift

*Drift* is a difference that reconciliation reports but does not change. For example, a column has a different length in the model and in the database.

```csharp
var result = await connection.ReconcileTableAsync<User>();

foreach (var d in result.Drift)
{
    logger.LogWarning("Schema drift: {Drift}", d);
    // Schema drift: Column 'email': expected length 320, found length 100
}
```

You can use a plan to fail a CI build when a table has drifted:

```csharp
var plan = await connection.GetTableReconciliationPlanAsync<User>();
if (plan.HasDrift)
{
    throw new InvalidOperationException(
        $"The database differs from the model: {string.Join("; ", plan.Drift)}");
}
```

Reconciliation also reports a column that exists in the database but not in the model.

### What reconciliation compares

| Element | Compared | Not compared |
|---------|----------|--------------|
| Column | Nullability, length, precision, scale, whether it auto-increments, and the collation, start, step and comment if the model names them | The SQL type name |
| Generated column | The expression, and whether the model asks for stored values | — |
| Primary key | Columns | The constraint name |
| Unique constraint | Name and columns | — |
| Index | Everything, including expressions, conditions and included columns | — |
| Check constraint | Name | The expression |
| Default constraint | Whether the column has a default | The expression |
| Foreign key | Name, columns, referenced schema, table and columns, `ON DELETE` and `ON UPDATE` | The difference between `NO ACTION` and `RESTRICT` |
| Policy or filtered view | Everything, including the conditions | — |
| Permissions | The roles in the model | Roles that are not in the model |

Reconciliation does not compare the other expressions and type names because databases rewrite them. For example, PostgreSQL returns `varchar` as `character varying`, and SQL Server returns the default `0` as `((0))`. A text comparison would report differences that do not exist.

Policies, indexes and generated columns are different. DapperMatic lets the database rewrite the expression from your model too, on an empty temporary table, and compares the two results. Where the database keeps the original text, DapperMatic compares that text.

Reconciliation compares a length, precision or scale only when both the model and the database specify one.

## Safe column alterations

Reconciliation can change an existing column when the change cannot lose data. To allow this, pass `applySafeAlterations: true`:

```csharp
var result = await connection.ReconcileTableAsync<User>(applySafeAlterations: true);

foreach (var a in result.Altered)
{
    Console.WriteLine($"Altered {a}");
    // Altered Column 'email': length 100 to 320
    // Altered Column 'nickname': NOT NULL to NULL
}
```

| Difference | Result |
|------------|--------|
| The model has a greater length | Reconciliation increases the length of a variable-length column, such as `varchar`. It reports drift for a fixed-length column, such as `char(5)`. |
| The model has a greater decimal precision | Reconciliation increases the precision if no digits are lost. It changes `decimal(10,2)` to `decimal(12,2)`. It does not change `decimal(10,2)` to `decimal(10,4)`, because that leaves fewer digits before the decimal point. |
| The model allows nulls and the column does not | Reconciliation allows nulls, except in a primary key column. |
| The model has a smaller length or precision, or does not allow nulls | Reconciliation reports drift. |
| The model has a different type, such as `bigint` instead of `int` | Reconciliation reports drift. |

Reconciliation keeps the column's type, collation, default and comment. For example, it changes `nvarchar(50)` to `nvarchar(200)`, and never to `varchar(200)`. See [AlterColumnIfExistsAsync](./column-methods#altercolumnifexistsasync) for how this works on each database.

In a plan, `Alterations` lists these changes. If you do not pass `applySafeAlterations: true`, the plan lists them in `Drift` instead.

A database can refuse a change even when it is safe for your data. For example, PostgreSQL does not let you change the type of a column that a view uses. Reconciliation then reports the change as [blocked](#blocked-elements) and continues with the others. See [Views, triggers, functions and procedures](../migrations#views-triggers-functions-and-procedures).

The same parameter lets reconciliation change a policy or filtered view that differs from the model. `ProviderElementChanges` lists these changes, and also the policies that it creates, renames or drops.

## Renames

To rename an element, change its name in the model and add the old name to [`PreviousNames`](../data-annotations#renaming-with-previousnames):

```csharp
[DmTable("app", "customers", PreviousNames = new[] { "users" })]
public class Customer
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("email_address", length: 320, PreviousNames = new[] { "email" })]
    public string EmailAddress { get; set; } = default!;
}

var result = await connection.ReconcileTableAsync<Customer>();

foreach (var r in result.Renamed)
{
    Console.WriteLine($"Renamed {r}");
    // Renamed Table 'users' to 'customers'
    // Renamed Column 'email' to 'email_address'
}
```

Reconciliation makes the renames first, and then adds missing elements. In a plan, `Renames` lists them.

The result depends on which names exist in the database:

| In the database | Result |
|-----------------|--------|
| The current name | Reconciliation does nothing. |
| One previous name | Reconciliation renames the element. |
| None of the names | Reconciliation creates the element. |
| The current name and a previous name | Reconciliation renames nothing. If the element is a table or column, it reports the previous name as drift. |
| Two or more previous names, but not the current name | Reconciliation cannot know which one to rename. It reports the element as [blocked](#blocked-elements). |

::: warning Renames affect a running application immediately
If an older version of your application uses the same database, its queries fail after the rename. If it also reconciles its older model, it adds the old column again. The migrator prevents the second problem, but not the first. See [When the rename happens](../migrations#when-the-rename-happens).
:::

### Undeclared renames

If you rename a column in the model but do not add its old name to `PreviousNames`, reconciliation adds a new, empty column. It reports the old column as drift. If the two columns look like a rename, the message suggests `PreviousNames`.

### Generated names

If you do not name an index or constraint, DapperMatic creates a name from the table and column names, such as `ix_users_email`. When you rename the table or column, you do not need to declare the old index name. Reconciliation finds the index and does not create a second one.

Reconciliation renames these elements only where the database can do it without rebuilding anything:

| Database | Renamed automatically |
|----------|-----------------------|
| PostgreSQL, SQL Server | All indexes and constraints |
| MySQL, MariaDB | Indexes and unique constraints |
| SQLite | Indexes |

Other elements keep their old generated name.

## Replacing indexes

If an index in the model differs from the one with the same name in the database, reconciliation reports drift. To replace the index, pass `replaceIndexes: true`:

```csharp
var result = await connection.ReconcileTableAsync<User>(replaceIndexes: true);

foreach (var r in result.ReplacedIndexes)
{
    Console.WriteLine($"Replaced {r}");
    // Replaced Index 'ix_users_email': (email) is now (tenant_id, email)
}
```

See [the rules for changing an index](../migrations#changing-an-index). The migrator replaces indexes by default.

`ReducedIndexes` lists the indexes that the database has without a part that it [does not support](./index-methods#what-each-database-supports). `IgnoredIndexes` lists the indexes that are [for another database](../data-annotations#indexes-for-one-database).

## Updating generated columns

If a [generated column](../data-annotations#generated-columns) has another expression in the model than in the database, reconciliation reports drift. To change the expression, pass `updateGeneratedColumns: true`:

```csharp
var result = await connection.ReconcileTableAsync<OrderLine>(updateGeneratedColumns: true);

foreach (var u in result.UpdatedGeneratedColumns)
{
    Console.WriteLine($"Updated {u}");
    // Updated Column 'total': (price * quantity) STORED is now (price * quantity - discount) STORED
}
```

See [the rules for changing a generated column](../migrations#changing-a-generated-column). The migrator updates generated columns by default.

## Updating collations

If a column has another [collation](../data-annotations#collations) than the model names, reconciliation reports drift. To change the collation, pass `updateCollations: true`:

```csharp
var result = await connection.ReconcileTableAsync<User>(updateCollations: true);

foreach (var u in result.UpdatedCollations)
{
    Console.WriteLine($"Updated {u}");
    // Updated Column 'code': collation SQL_Latin1_General_CP1_CI_AS is now Latin1_General_BIN2
}
```

If the model does not name a collation, reconciliation does not compare it. See [the rules for changing a collation](../migrations#changing-a-collation).

## Updating comments

If the [comment](../data-annotations#comments) of the table or a column differs from the model, reconciliation reports drift. To change the comments, pass `updateComments: true`:

```csharp
var result = await connection.ReconcileTableAsync<Order>(updateComments: true);

foreach (var u in result.UpdatedComments)
{
    Console.WriteLine($"Updated {u}");
    // Updated Column 'total': comment (none) is now 'Total in euros, with tax'
}
```

If the model has no comment, reconciliation does not compare it. An empty text in the model removes the comment.

## Drops

Declare the columns, constraints and indexes that a table no longer has:

```csharp
[DmTable("app", "customers")]
[DmDroppedColumns("fax")]
[DmDroppedConstraints("ck_customers_age")]
[DmDroppedIndexes("ix_customers_city")]
public class Customer
{
    // ...
}
```

Reconciliation drops them only if you set `applyDrops`. Otherwise, it reports them as drift.

```csharp
var result = await connection.ReconcileTableAsync<Customer>(applyDrops: true);

foreach (var drop in result.Dropped)
{
    Console.WriteLine($"Dropped {drop}");
    // Dropped Index 'ix_customers_fax' (used column 'fax')
    // Dropped Column 'fax'
}
```

::: danger
Dropping a column deletes its data. To see what would be dropped, call `GetTableReconciliationPlanAsync` with `applyDrops: true` and read `Drops`.
:::

The [`DmReconcileElements`](#choosing-what-to-reconcile) flags do not affect drops. See [the rules for drops](../migrations#rules). The migrator applies drops by default.

## Blocked elements

`Blocked` lists the changes that reconciliation could not make, each with a reason.

```csharp
var result = await connection.ReconcileTableAsync<User>(DmReconcileElements.Indexes);

foreach (var b in result.Blocked)
{
    logger.LogWarning("Blocked: {Blocked}", b);
    // Blocked: Index 'ix_users_email' (requires column(s) email, which are not
    // present and not being added)
}
```

| Reason | What to do |
|--------|------------|
| A required column is missing. This happens when you reconcile indexes or constraints without columns. | Include `DmReconcileElements.Columns`. |
| The database refused the change. | Read the reason and remove the cause. For example, drop the view that uses the column. |
| Two or more previous names exist. | Drop or rename the elements that you do not need. |
| The database server does not support the element. For example, MySQL before 8.0.16 has no check constraints. | Nothing. `Unsupported` is `true` for these elements. |

::: warning SQL Server transactions
SQL Server ends the transaction when it refuses certain column changes. Reconciliation finds the known cases before it tries the change, and reports them in `Blocked`. Examples are an indexed decimal column, and a column used by a `SCHEMABINDING` view. Members of `db_owner` can find these views. Other users need [two permissions](../migrations#changing-a-column). If SQL Server ends the transaction in a case that reconciliation did not find, the call fails with an exception.
:::

## Choosing what to reconcile

By default, reconciliation adds every kind of element. Use `DmReconcileElements` to choose some of them:

```csharp
// Only columns
await connection.ReconcileTableAsync<User>(DmReconcileElements.Columns);

// Columns and indexes
await connection.ReconcileTableAsync<User>(
    DmReconcileElements.Columns | DmReconcileElements.Indexes);

// Only report drift
var plan = await connection.GetTableReconciliationPlanAsync<User>(DmReconcileElements.None);
```

| Flag | Adds |
|------|------|
| `None` | Nothing |
| `Columns` | Missing columns |
| `PrimaryKey` | The primary key, if the table has none |
| `UniqueConstraints` | Missing unique constraints |
| `CheckConstraints` | Missing check constraints |
| `DefaultConstraints` | Missing default constraints |
| `Indexes` | Missing indexes |
| `ForeignKeyConstraints` | Missing foreign keys |
| `ProviderElements` | What only one database has, such as missing policies |
| `All` | Everything (the default) |

The flags also decide which elements reconciliation renames. They have these exceptions:

- If the table does not exist, reconciliation creates it with everything in the model.
- If the table exists under a previous name, reconciliation renames it for every flag except `None`.
- Reconciliation always reports drift for every kind of element.

::: warning A new column brings its index and constraints
When reconciliation adds a column, it also creates the index and constraints that the column declares, even if you chose only `Columns`. In that case, they get generated names. If you also include `Indexes` or the constraint flags, they get the names from the model.
:::

## Fingerprints

A comparison takes several database queries for each table. You can avoid it when the model has not changed since the last reconciliation. `DmTableFingerprint` creates a SHA-256 hash of a model, which you can save and compare:

```csharp
var model = DmTableFactory.GetTable(typeof(User));
var fingerprint = DmTableFingerprint.Compute(model);   // 64 hexadecimal characters

if (fingerprint != storedFingerprint)
{
    var result = await connection.ReconcileTableAsync(model);
    if (result.Blocked.Count == 0)
    {
        storedFingerprint = fingerprint;
    }
}
```

Most applications do not need this code, because the [migrator](../migrations) does it for you.

The fingerprint includes the table's names, every column and its settings, every index and constraint, attributes for one database such as policies, and the names that you declare as dropped. The order of the columns matters, but the order in which you declare indexes and constraints does not. The same model always gives the same fingerprint, on every machine.

Note the following:

- **Changes made by hand.** The fingerprint describes the model, not the table. It does not change when someone drops an index in the database.
- **Expression functions.** DapperMatic cannot compare the code in `DefaultExpressionFunc` or `CheckExpressionFunc`. The fingerprint includes only whether a function exists.
- **`DmTableFactory.Configure`.** Configure each model the same way in every instance of your application. Otherwise, the instances get different fingerprints.
- **DapperMatic upgrades.** A new version can produce a different fingerprint for the same class. The only effect is one extra comparison.

To find out why a fingerprint changed, compare the output of `DmTableFingerprint.GetCanonicalForm(model)` for both models. It contains one line for each element.

## Limits

- **Reconciliation drops only what you declare**, and only with `applyDrops`. See [Drops](#drops).
- **Reconciliation does not make changes that can lose data**, such as reducing a length or changing a type. Use `AlterColumnIfExistsAsync`.
- **Each call reconciles one table.** A foreign key needs its referenced table to exist, so reconcile the referenced table first. The [migrator](../migrations) does this for you.

### Transactions

To undo all changes after a failure, pass a transaction. This works on PostgreSQL, SQL Server and SQLite. MySQL and MariaDB commit each schema change immediately, so earlier changes remain after a failure.

If the model has policies or permissions for PostgreSQL or SQL Server and you do not pass a transaction, reconciliation uses its own. A failure then undoes every change.

On SQLite, most changes rebuild the table. DapperMatic refuses to rebuild a table inside a transaction if foreign keys are on and another table references it. See [SQLite](../providers#sqlite).
