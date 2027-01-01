# Errors and Sessions

This page describes two helpers that work the same way on different databases:

- `DmDatabaseErrors` identifies the kind of error that a database returned.
- `DmSession` sets values on a connection, which row-level security policies can read.

## Classifying Database Errors

Each database driver has its own exception type and error codes. `DmDatabaseErrors.Classify` converts them to one enum:

```csharp
using MJCZone.DapperMatic;

try
{
    await connection.ExecuteAsync("INSERT INTO users (email) VALUES (@email)", new { email });
}
catch (Exception ex) when (DmDatabaseErrors.Classify(ex) == DmDatabaseErrorKind.UniqueViolation)
{
    // The email address already exists
}
```

`Classify` also looks inside wrapped exceptions. It returns `Timeout` for a .NET `TimeoutException`, and `Unknown` for an error that it does not recognize.

To find out whether you can try an operation again, call `DmDatabaseErrors.IsTransient(ex)`. It returns `true` for a deadlock, a timeout or a failed connection.

## Session Values for Row-Level Security

`DmSession.SetAsync` sets values on an open connection. Your row-level security policies can then read them, for example to find the current tenant. See [Row-Level Security](./row-level-security) for example policies.

```csharp
using MJCZone.DapperMatic.Security;

await DmSession.SetAsync(connection, new Dictionary<string, object?> { ["app.tenant_id"] = tenantId });
```

| Database | Name | How to read the value in SQL |
|----------|------|------------------------------|
| PostgreSQL | Must contain a dot, such as `app.tenant_id` | `NULLIF(current_setting('app.tenant_id', true), '')` |
| SQL Server | Any name up to 128 characters | `SESSION_CONTEXT(N'tenant_id')` |
| MySQL, MariaDB | A variable name, such as `tenant_id` | `@tenant_id` |
| SQLite | Not supported | |

On SQLite, `SetAsync` throws `NotSupportedException`. `connection.SupportsSessionValues()` tells whether the database has session values.

If a value is a list, `SetAsync` joins the items with commas.

On SQL Server, you cannot change a value after you set it. You can set it again after the connection returns to the pool.

On MySQL and MariaDB, add `AllowUserVariables=True` to the connection string. With the MySql.Data driver, also add `ConnectionReset=True`.

The values stay on the connection until you close it. The driver then clears them, unless your connection string turns off connection reset.

::: warning PostgreSQL: use NULLIF
After a pooled connection is reset, PostgreSQL returns an empty string instead of `NULL` for a value that you have not set again. An expression such as `''::uuid` then causes an error. `NULLIF` converts the empty string to `NULL`, so the policy matches no rows.
:::

::: danger Do not use DmSession with PgBouncer in transaction mode
In transaction or statement mode, PgBouncer shares one database connection between clients. Another client could read data with your tenant's values. Connect directly, use session mode, or [set the values for one transaction](./row-level-security#things-to-watch-for-on-postgresql).
:::

::: warning MySql.Data does not reset pooled connections by default
Without a reset, the next request on the same connection can read the previous request's values, such as another tenant's ID. To prevent this, `SetAsync` throws an exception with this driver unless the connection string contains `ConnectionReset=True` or `Pooling=False`. The MySqlConnector driver resets connections by default.
:::
