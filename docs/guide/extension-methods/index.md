# Extension Methods

DapperMatic provides a comprehensive set of extension methods for `IDbConnection` that enable DDL (Data Definition Language) operations across multiple database providers. These methods allow you to create, modify, and introspect database schemas programmatically.

## Overview

All extension methods follow consistent patterns:

- **Async operations** - All methods are asynchronous and return `Task` or `Task<T>`
- **Provider agnostic** - Same API works across SQL Server, MySQL, PostgreSQL, and SQLite
- **Transaction support** - Optional `IDbTransaction` parameter for atomic operations
- **Generic and `Type` overloads** - You can pass a model as a type argument, `CreateTableIfNotExistsAsync<Order>()`, or as a `Type`, `CreateTableIfNotExistsAsync(typeof(Order))`
- **Cancellation support** - `CancellationToken` parameter for graceful cancellation

## False or an Exception

Methods such as `Create...IfNotExistsAsync`, `Rename...IfExistsAsync` and `Drop...IfExistsAsync` return `true` if they changed something.

They return `false` if there was nothing to do:

- What you want to change or drop does not exist, or what you want to create exists already.
- It already has the new name.
- Another column, index, schema, or check, unique or foreign key constraint already has the new name.
- The database ignores what you ask for. Examples are schemas on MySQL and SQLite, the name of a primary key on MySQL, comments on SQLite, and check constraints on MySQL 5.7.

They throw an exception in these cases:

| Exception | When |
|-----------|------|
| `ArgumentException` | A name is empty, or has a [character that DapperMatic does not support](../models#names). DapperMatic checks the new name first, so you get this exception on every database, and also if the thing that you rename does not exist |
| `NotSupportedException` | The database cannot do it, and ignoring that would leave you without something you need. Examples are creating a sequence on SQLite, and renaming a schema on SQL Server |
| `DbException` | The database refuses the change. For example, another table or view already has the new name |

Two kinds of names have other rules:

- **Schemas on MySQL and SQLite**: DapperMatic ignores schema names there, so the schema methods return `false` for any name.
- **Roles, users and logins**: their names can have any character.

To find out beforehand what a database can do, use the `Supports...` methods, such as `connection.SupportsSchemaRenames()`.

## Method Categories

The extension methods are organized into logical groups based on the database objects they operate on:

### [General Methods](./general-methods)

Core utility methods for connection testing and provider detection.

### [Schema Methods](./schema-methods)

Methods for creating, checking, and managing database schemas.

### [Table Methods](./table-methods)

Complete table lifecycle management including creation, modification, and introspection. You can also [copy a table to another kind of database](./table-methods#copying-a-table-to-another-kind-of-database).

### [Column Methods](./column-methods)

Column-specific operations for adding, modifying, and removing table columns.

### [Primary Key Methods](./primary-key-constraint-methods)

Primary key constraint creation, modification, and removal.

### [Check Constraint Methods](./check-constraint-methods)

Business rule enforcement through check constraints.

### [Default Constraint Methods](./default-constraint-methods)

Default value constraint management.

### [Foreign Key Methods](./foreign-key-constraint-methods)

Relationship management through foreign key constraints.

### [Unique Constraint Methods](./unique-constraint-methods)

Uniqueness enforcement through unique constraints.

### [Index Methods](./index-methods)

Performance optimization through database indexes.

### [View Methods](./view-methods)

Database view creation, modification, and management.

### [Sequence Methods](./sequence-methods)

Create, change and drop sequences on PostgreSQL, SQL Server and MariaDB.

### [Reconciliation Methods](./reconciliation-methods)

Update an existing table to match its model. Reconciliation adds missing columns, indexes and constraints, and makes the renames that you declare. It drops only what you declare as dropped, and only if you ask for it. To update all your tables at once, use the [migrator](../migrations).

### [PostgreSQL Methods](./postgresql-methods)

Manage what only PostgreSQL has: policies, exclusion constraints, enums, domains, extensions, grants, roles, session value functions, security-invoker views, triggers, functions and materialized views.

### [SQL Server Methods](./sql-server-methods)

Manage what only SQL Server has: security policies, permissions, roles, logins, users, triggers and functions.

### [MySQL Methods](./mysql-methods)

Manage what only MySQL and MariaDB have: filtered views, permissions, session value functions, roles, users, triggers and functions.

### [SQLite Methods](./sqlite-methods)

Manage triggers on SQLite.

## Common Usage Patterns

### Basic Connection Usage

```csharp
using var connection = new SqlConnection(connectionString);

// Perform DDL operations
await connection.CreateSchemaIfNotExistsAsync("app");
var myTable = new DmTable("app", "MyTable", columns);
await connection.CreateTableIfNotExistsAsync(myTable);
```

### Transaction-Based Operations

```csharp
using var transaction = connection.BeginTransaction();
try
{
    var usersTable = new DmTable("dbo", "Users", userColumns);
    var ordersTable = new DmTable("dbo", "Orders", orderColumns);
    await connection.CreateTableIfNotExistsAsync(usersTable, tx: transaction);
    await connection.CreateTableIfNotExistsAsync(ordersTable, tx: transaction);

    transaction.Commit();
}
catch
{
    transaction.Rollback();
    throw;
}
```

### Introspection and Schema Discovery

```csharp
// Discover existing schema
var tables = await connection.GetTablesAsync("dbo");
var columns = await connection.GetColumnsAsync("dbo", "Users");
var foreignKeys = await connection.GetForeignKeyConstraintsAsync("dbo", "Users");

// Check for existence before creating
if (!await connection.DoesTableExistAsync("dbo", "Users"))
{
    var userTable = new DmTable("dbo", "Users", userColumns);
    await connection.CreateTableIfNotExistsAsync(userTable);
}
```

## Provider Support Matrix

| Method Category    | SQL Server | MySQL | PostgreSQL | SQLite   |
| ------------------ | ---------- | ----- | ---------- | -------- |
| General Methods    | ✅         | ✅    | ✅         | ✅       |
| Schema Methods     | ✅         | ✅    | ✅         | ⚠️\*     |
| Table Methods      | ✅         | ✅    | ✅         | ✅       |
| Column Methods     | ✅         | ✅    | ✅         | ⚠️\*\*   |
| Constraint Methods | ✅         | ✅    | ✅         | ⚠️\*\*\* |
| Index Methods      | ✅         | ✅    | ✅         | ✅       |
| View Methods       | ✅         | ✅    | ✅         | ✅       |
| Sequence Methods   | ✅         | ⚠️†   | ✅         | ❌       |

**Notes:**

- \*SQLite doesn't have schemas but methods work with default schema
- \*\*SQLite has limited column modification capabilities - DapperMatic overcomes these limitations by automatically recreating tables with data preservation when needed
- †MariaDB has sequences, MySQL does not
- \*\*\*SQLite has limited constraint support (no foreign keys by default)

## Error Handling

DapperMatic extension methods throw standard .NET exceptions:

```csharp
try
{
    var invalidTable = new DmTable("dbo", "InvalidTable", invalidColumns);
    await connection.CreateTableIfNotExistsAsync(invalidTable);
}
catch (InvalidOperationException ex)
{
    // Handle DapperMatic-specific errors
    Console.WriteLine($"Configuration error: {ex.Message}");
}
catch (SqlException ex)
{
    // Handle database-specific errors
    Console.WriteLine($"Database error: {ex.Message}");
}
catch (TimeoutException ex)
{
    // Handle timeout errors
    Console.WriteLine($"Operation timed out: {ex.Message}");
}
```

## Best Practices

1. **Use transactions** for related operations
2. **Check existence** before creating objects
3. **Set appropriate timeouts** for complex operations
4. **Use cancellation tokens** for long-running tasks
5. **Handle provider differences** gracefully
6. **Test thoroughly** across your target providers
7. **Use introspection** to understand existing schemas

Explore the specific method categories to learn about the detailed capabilities available for each type of database object.
