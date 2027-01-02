# Installation

## Prerequisites

- .NET 10.0 or later (tested on .NET 10 and .NET 11)
- A supported database:
  - SQL Server 2017+, 2019, 2022
  - MySQL 5.7+, 8.4, 9.0 / MariaDB 10.11+, 11.1
  - PostgreSQL 15+, 16+ (with optional PostGIS extension support)
  - SQLite 3.35+

## Install via NuGet

Add the DapperMatic package to your project:

::: code-group
```bash [.NET CLI]
dotnet add package MJCZone.DapperMatic

# Optional: Add your preferred Dapper version (supports 2.1.35-2.1.66+)
# dotnet add package Dapper --version 2.1.66
```

```xml [PackageReference]
<PackageReference Include="MJCZone.DapperMatic" Version="0.*" />

<!-- Optional: Add your preferred Dapper version (supports 2.1.35-2.1.66+) -->
<!-- <PackageReference Include="Dapper" Version="2.1.66" /> -->
```

```powershell [Package Manager]
Install-Package MJCZone.DapperMatic

# Optional: Add your preferred Dapper version (supports 2.1.35-2.1.66+)
# Install-Package Dapper -Version 2.1.66
```
:::

## Database Provider Packages

You'll also need the appropriate database provider package:

::: code-group
```bash [SQL Server]
# Recommended
dotnet add package Microsoft.Data.SqlClient
# Alternative
dotnet add package System.Data.SqlClient
```

```bash [MySQL]
# Recommended
dotnet add package MySqlConnector
# Alternative
dotnet add package MySql.Data
```

```bash [PostgreSQL]
dotnet add package Npgsql
```

```bash [SQLite]
# Recommended
dotnet add package Microsoft.Data.Sqlite
# Alternative
dotnet add package System.Data.SQLite
```
:::

## Upgrading from 0.3.3

**DapperMatic now uses names exactly as you write them.** Earlier versions removed some characters, so a method could change or drop the wrong table. Two things can be different for you:

- **Underscores at the start or end of a name now stay.** Earlier versions created a table `users` for a model with the name `_users`. To rename the existing table, add its current name to `PreviousNames`. To keep it, change the name in the model to `users`. The same applies to columns, indexes and constraints. See [Renames](./extension-methods/reconciliation-methods#renames).
- **Names in quotes or brackets are not found any more.** Write `Users`, not `[Users]`. DapperMatic adds the quotes itself.

::: warning Check your models before you run a migration
If a name in a model starts or ends with `_`, the migrator does not find the old table or column. Without `PreviousNames`, it creates a new, empty one.
:::

`GetQuotedIdentifier` also keeps every character now, and doubles a quote character inside the name.

## Upgrading from 0.2.0

### Removed features

DapperMatic now contains only the schema features and the Dapper type mapping. This release removes:

- **The web packages**, `MJCZone.DapperMatic.AspNetCore` and `MJCZone.DapperMatic.GraphQL`. You can still use version 0.2.0 of these packages with version 0.2.0 of `MJCZone.DapperMatic`.
- **The query and row methods** in `MJCZone.DapperMatic.Dml`, such as `InsertAsync` and `From<T>()`. Use Dapper or another query library.
- **The attributes for those methods**: `DmRelation`, `DmSoftDelete`, `DmConcurrencyToken`, `DmTenantKey`, `DmCreatedAt`, `DmCreatedBy`, `DmUpdatedAt` and `DmUpdatedBy`. If a property used `DmRelation`, add `[DmIgnore]`. Otherwise, DapperMatic treats the property as a column.
- **The access policies** `DmPolicy`, `DmAccessContext` and `DmTenant`, and the `DmTelemetry` class.

### SQL Server changes

Two default column types are different on SQL Server. They apply only to new columns. Upgrading does not change existing columns, and reconciliation does not report them.

**Text columns are now `nvarchar` instead of `varchar`.** This prevents the loss of characters that are not in the `varchar` code page. Set `isUnicode: false` to keep `varchar` in these cases:

- The new column has a foreign key to an existing `varchar` column. SQL Server requires the same type.
- The column is longer than 4,000 characters and has an index. It would become `nvarchar(max)`, which you cannot index.
- The column is in an index key and is longer than 850 characters, or 450 characters in a clustered index.

**`DateTime` columns are now `datetime2` instead of `datetime`.** `DapperMaticTypeMapping.Initialize()` also makes Dapper send `datetime2` values.

::: warning Check queries that compare dates for equality
If a query compares an existing `datetime` column with a value that you read from it, the query can now find no rows. Optimistic concurrency checks often do this. See [Existing datetime columns](./dml-query-support#existing-datetime-columns) for solutions.
:::

### API changes

- `IsUnicode` on `DmColumn` and `DmColumnAttribute` is now a `bool?`. `null` means the database's default.
- `DmSession.SetAsync` now throws an exception with the MySql.Data driver, unless the connection string contains `ConnectionReset=True` or `Pooling=False`.

::: danger If you use DmSession with MySql.Data in version 0.2.0
Add `ConnectionReset=True` to your connection string now, even if you do not upgrade. Without it, a request can read the previous request's session values, such as another tenant's ID. Version 0.2.0 does not check this. See [Session Values](./errors-and-sessions#session-values-for-row-level-security).
:::

## Verify Installation

Create a simple test to verify everything is working:

```csharp
using MJCZone.DapperMatic;
using Microsoft.Data.SqlClient;

var connectionString = "your-connection-string";
using var connection = new SqlConnection(connectionString);

// Get database version
var version = await connection.GetDatabaseVersionAsync();
Console.WriteLine($"Connected to: {version}");
```

## Next Steps

Now that you have DapperMatic installed, check out:
- [Providers](./providers) to learn about database-specific features
- [Extension Methods](/guide/extension-methods/) to explore available operations