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

## Upgrading from 0.2.0

DapperMatic is now the schema library alone. Schema methods, reconciliation, migrations and the Dapper type mapping are unchanged. These are gone:

- The `MJCZone.DapperMatic.AspNetCore` and `MJCZone.DapperMatic.GraphQL` packages. Version 0.2.0 of each stays on NuGet and works with version 0.2.0 of `MJCZone.DapperMatic`.
- The row methods and queries in `MJCZone.DapperMatic.Dml` (`InsertAsync`, `From<T>()` and the rest), with the attributes only they used: `DmRelation`, `DmSoftDelete`, `DmConcurrencyToken`, `DmTenantKey`, `DmCreatedAt`, `DmCreatedBy`, `DmUpdatedAt` and `DmUpdatedBy`. Mark a property that held a relation with `[DmIgnore]`, or it is taken for a column. Write queries with Dapper or another query library.
- The access policies in `MJCZone.DapperMatic.Security` (`DmPolicy`, `DmAccessContext`, `DmTenant`), and `DmTelemetry`.

On SQL Server, two defaults changed for columns created from now on. Existing columns are left as they are, and reconciliation does not report them.

- **Text is `nvarchar`** where it was `varchar`, which stored every character outside its code page as `?`. Set `isUnicode: false` to keep `varchar`. These columns need that, or a shorter length:
  - A new column with a foreign key to an existing `varchar` column, because SQL Server requires both to have the same type.
  - An indexed, unique or key column longer than 4,000 characters, which would become `nvarchar(max)` and cannot be indexed. An `nvarchar` key also holds half as many characters: 850 in an index, 450 in a clustered primary key.
- **`DateTime` is `datetime2`** where it was `datetime`, and `DapperMaticTypeMapping.Initialize()` makes Dapper send `datetime2`. **If your queries compare a date column for equality** with a value read from it, as optimistic concurrency checks do, they stop matching existing `datetime` columns: convert those columns or keep `datetime` throughout, as [Dates on SQL Server](./dml-query-support#dates-on-sql-server) shows.
- `IsUnicode` on `DmColumn` and `DmColumnAttribute` is now a `bool?`, where null leaves the choice to the provider.

`DmSession.SetAsync` now throws with MySql.Data unless the connection string has `ConnectionReset=True` or `Pooling=False`. **Version 0.2.0 does not check this**: MySql.Data returns connections to its pool with their session values, so the next request can read the previous tenant's. If you use both, add `ConnectionReset=True` whether or not you upgrade. See [Session Values](./errors-and-sessions#session-values-for-row-level-security).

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