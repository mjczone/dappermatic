# Errors and Sessions

Two helpers do the same thing on every provider: one tells you what kind of error a database reported, the other sets values on a connection for the database's own row-level security.

## Classifying Database Errors

Each driver has its own exception type and error numbers. `DmDatabaseErrors` turns them into one enum, from the error codes rather than the messages:

```csharp
using MJCZone.DapperMatic;

try
{
    await connection.ExecuteAsync("INSERT INTO users (email) VALUES (@email)", new { email });
}
catch (Exception ex) when (DmDatabaseErrors.Classify(ex) == DmDatabaseErrorKind.UniqueViolation)
{
    // The address is taken
}
```

An exception that wraps the database's error is classified by the error it wraps. A .NET `TimeoutException` is a `Timeout`, wherever it comes from. Any other error that is not a database's, or is not recognized, is `Unknown`.

`DmDatabaseErrors.IsTransient(ex)` is true for a deadlock, a timeout or a failed connection, where running the operation again may work.

## Session Values for Row-Level Security

`DmSession.SetAsync` sets values on a connection's session, which row-level security policies in the database can read:

```csharp
using MJCZone.DapperMatic.Security;

await DmSession.SetAsync(connection, new Dictionary<string, object?> { ["app.tenant_id"] = tenantId });
```

| Provider | Name | Read in the database as |
|----------|------|-------------------------|
| PostgreSQL | Dotted, such as `app.tenant_id` | `current_setting('app.tenant_id', true)` |
| SQL Server | Any, up to 128 characters | `SESSION_CONTEXT(N'tenant_id')`; it cannot be changed again in the same session |
| MySQL, MariaDB | A variable name, such as `tenant_id` | `@tenant_id`; needs `AllowUserVariables=True` in the connection string, and with MySql.Data `ConnectionReset=True` too |
| SQLite | Not supported | |

A list is set as its values joined by commas. The values last as long as the session, and drivers clear them when the connection goes back to the pool, unless that reset is turned off in the connection string.

::: warning MySql.Data does not reset pooled connections by default
The next request to use the connection would read the previous one's values, such as another tenant's id. `SetAsync` therefore throws with that driver unless the connection string has `ConnectionReset=True` or `Pooling=False`. MySqlConnector resets connections by default.
:::
