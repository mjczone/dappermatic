# Triggers

A trigger is SQL that the database runs when rows in a table change. You can declare triggers on your models. `CreateTableIfNotExistsAsync` and the [migrator](./migrations) then create them, and the migrator changes them when you change the model.

```csharp
[DmTable("app", "orders")]
[DmPostgreSqlTrigger(
    "orders_log",
    DmPostgreSqlTriggerTiming.After,
    DmPostgreSqlTriggerEvents.Update,
    "INSERT INTO {schema}.order_log (order_id, total) VALUES (NEW.id, NEW.total);")]
[DmSqlServerTrigger(
    "orders_log",
    DmSqlServerTriggerTiming.After,
    DmSqlServerTriggerEvents.Update,
    "INSERT INTO {schema}.order_log (order_id, total) SELECT id, total FROM inserted;")]
public class Order
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("total", precision: 10, scale: 2)]
    public decimal Total { get; set; }
}
```

Each database uses its own attribute and ignores the others. `{schema}` stands for the schema of the table.

::: danger
DapperMatic does not check the SQL in a trigger. Never put text from a user in it.
:::

## Why each database has its own attribute

Triggers look alike, but they do not work alike. The biggest difference is how often a trigger runs:

- **PostgreSQL, MySQL, MariaDB and SQLite run it once for each row.** `NEW` and `OLD` are that one row. Only PostgreSQL can also run a trigger once for each statement.
- **SQL Server runs it once for each statement.** `inserted` and `deleted` are tables, with every row that the statement changed.

So you cannot replace `NEW` with `inserted` and keep the meaning. Take a trigger that adds a line to a log. If one `UPDATE` changes three rows, the trigger adds three lines on PostgreSQL. On SQL Server, a trigger that adds one line without looking at `inserted` adds only one line. The database reports no error. The numbers are just wrong.

There are more differences:

| | PostgreSQL | SQL Server | MySQL, MariaDB | SQLite |
|---|---|---|---|---|
| Runs for each | Row or statement | Statement | Row | Row |
| Before the change | Yes | No, but it can run instead of the change | Yes | Yes |
| Can change the new row | Yes, before the change | No, it updates the table itself | Yes, before the change | No |
| Several events in one trigger | Yes | Yes | Only MariaDB 12.0 and later | No |
| Condition (`When`) | Yes | No, use `IF` in the body | No, use `IF` in the body | Yes |
| Only for some columns (`UpdateOf`) | Yes | No, use `UPDATE(column)` in the body | Only MariaDB 12.0 and later | Yes |
| Where the SQL is | In a function, which DapperMatic creates | In the trigger | In the trigger | In the trigger |

One shared attribute would hide these differences, and the same model would do something else on each database. With separate attributes, you write each trigger the way that its database works.

## PostgreSQL

A PostgreSQL trigger calls a function. Give only the body, in PL/pgSQL. DapperMatic creates the function with the name of the table and the trigger, and changes, renames and drops it together with the trigger.

```csharp
[DmPostgreSqlTrigger(
    "orders_touch",
    DmPostgreSqlTriggerTiming.Before,
    DmPostgreSqlTriggerEvents.Insert | DmPostgreSqlTriggerEvents.Update,
    "NEW.updated_at := now(); RETURN NEW;")]
```

- **Before an insert or update, return `NEW`. Before a delete, return `OLD`.** If you return `NULL`, PostgreSQL skips the row.
- **For variables, start the body with `DECLARE`.** Write the `BEGIN` and `END` yourself then.
- **If you write the `BEGIN` and `END` yourself, always end with a `RETURN`.** This is also true after the change, where `RETURN NULL` is enough. DapperMatic adds it only to a body without `BEGIN`.
- **To skip updates that change nothing**, call PostgreSQL's own function: `Function = "pg_catalog.suppress_redundant_updates_trigger"`, before an update.

Set these properties for more:

| Property | Purpose |
|----------|---------|
| `When` | A condition, such as `OLD.total IS DISTINCT FROM NEW.total` |
| `UpdateOf` | The columns that an `UPDATE` must set to run the trigger |
| `ForEachStatement` | Run once for each statement |
| `OldTable`, `NewTable` | Names under which the body can read all the old and new rows as tables |
| `Function`, `Arguments` | Call a function of your own, instead of giving a body |
| `IsConstraint`, `IsDeferrable`, `IsInitiallyDeferred` | Let the trigger wait until the end of the transaction |
| `IsSecurityDefiner` | Run the body with the permissions of the owner of the function. The body then finds only tables in the schema of the table, so name the schema of every other one. |
| `IsEnabled` | Set it to `false` to turn the trigger off |

## SQL Server

`inserted` has the new rows and `deleted` has the old rows. Write a body that works for many rows, and also for none.

```csharp
[DmSqlServerTrigger(
    "orders_touch",
    DmSqlServerTriggerTiming.After,
    DmSqlServerTriggerEvents.Update,
    """
    SET NOCOUNT ON;
    UPDATE o SET updated_at = SYSUTCDATETIME() FROM {schema}.orders o JOIN inserted i ON i.id = o.id;
    """)]
```

You can also set `ExecuteAs`, `IsNotForReplication` and `IsEnabled`. The name of a trigger is unique in the schema, not only on its table.

::: warning OUTPUT does not work on a table with a trigger
SQL Server refuses `INSERT ... OUTPUT inserted.id` on a table that has an enabled trigger. Use `OUTPUT inserted.id INTO @ids`, or `SELECT SCOPE_IDENTITY()`. Entity Framework Core uses `OUTPUT` by default, so tell it about the trigger with `ToTable(t => t.HasTrigger("orders_touch"))`.
:::

## MySQL and MariaDB

Give the statements of the body. DapperMatic writes `BEGIN` and `END` around them.

```csharp
[DmMySqlTrigger(
    "orders_touch",
    DmMySqlTriggerTiming.Before,
    DmMySqlTriggerEvents.Update,
    "SET NEW.updated_at = UTC_TIMESTAMP();")]
```

- **The name of a trigger is unique in the database**, not only on its table.
- **MySQL can refuse to create a trigger** with the error "You do not have the SUPER privilege and binary logging is enabled". Binary logging is on by default since MySQL 8.0. Ask the administrator to turn on `log_bin_trust_function_creators`.
- **A changed trigger keeps its account.** MySQL runs a trigger with the permissions of the account that created it. If that is another account than yours, you need the privilege `SET_ANY_DEFINER` (`SET_USER_ID` before MySQL 8.2, `SET USER` on MariaDB, `SUPER` on MySQL 5.7). Without it, the change is refused and the old trigger stays.
- **Add `AllowUserVariables=true` to the connection string** if a body uses variables such as `@total`. MySqlConnector and MySql.Data both need it. Without it, DapperMatic throws an exception before it changes a table that has such a trigger.

## SQLite

Give one or more `INSERT`, `UPDATE`, `DELETE` or `SELECT` statements. Each trigger has one event. You can also set `When` and `UpdateOf`.

```csharp
[DmSqliteTrigger(
    "orders_log",
    DmSqliteTriggerTiming.After,
    DmSqliteTriggerEvent.Update,
    "INSERT INTO order_log (order_id, total) VALUES (NEW.id, NEW.total);",
    When = "OLD.total IS NOT NEW.total")]
```

The name of a trigger is unique in the database.

## Changing, renaming and dropping

Change the attribute, and the migrator changes the trigger on the next run.

To rename a trigger, give it the new name and set `PreviousNames`. To drop one, remove its attribute and declare the name as dropped:

```csharp
[DmTable("app", "orders")]
[DmPostgreSqlDroppedTriggers("orders_log")]
[DmSqlServerDroppedTriggers("orders_log")]
public class Order
{
    // ...
}
```

`[DmMySqlDroppedTriggers]` and `[DmSqliteDroppedTriggers]` do the same for the other databases.

- **If you only remove the attribute, the trigger stays.** It is then reported as [drift](./extension-methods/reconciliation-methods#drift), as is every other trigger that your model does not have.
- **A trigger that the database refuses stops the run with an exception.** On MySQL and MariaDB, the changes before it stay, because these databases cannot undo a schema change.
- **`ReconcileTableAsync` changes existing triggers only with `applySafeAlterations: true`.** It always creates missing ones. On MySQL and MariaDB, it also changes a trigger that would fail because the same call renames or drops a column.
- **If you rename or drop a column, change the triggers of the model in the same release.**
- **On PostgreSQL, a changed trigger keeps its comment**, and the owner, permissions and comment of the function that DapperMatic wrote for it. If someone gave that function other settings, such as `work_mem`, DapperMatic does not change the trigger, because the settings would be lost.
- **Triggers of the model do not stop a change to a column.** If necessary, the migrator drops them, changes the column, and creates them again. For other triggers, see [what the migrator does](./migrations#dropping-or-renaming-a-column-that-a-trigger-uses).

## Without a model

Use the trigger methods for [PostgreSQL](./extension-methods/postgresql-methods#triggers), [SQL Server](./extension-methods/sql-server-methods#triggers), [MySQL](./extension-methods/mysql-methods#triggers) and [SQLite](./extension-methods/sqlite-methods).
