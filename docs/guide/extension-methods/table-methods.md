# Table Methods

Table methods provide comprehensive functionality for managing database tables across all supported providers. These methods handle table creation, introspection, modification, and deletion operations.

## Quick Navigation

- [Table Existence Checking](#table-existence-checking)
  - [DoesTableExistAsync](#doestableexistasync) - Check if table exists
- [Table Creation](#table-creation)
  - [CreateTableIfNotExistsAsync](#createtableifnotexistsasync) - Create table from DmTable model
  - [CreateTableIfNotExistsAsync (Components)](#createtableifnotexistsasync-individual-components) - Create table from individual components
- [Table Discovery](#table-discovery)
  - [GetTableNamesAsync](#gettablenamesasync-names-only) - Get list of table names with filtering
  - [GetTablesAsync](#gettablesasync-full-models) - Get complete table models with structure
  - [GetTableAsync](#gettableasync) - Get single table model by name
- [Table Modification](#table-modification)
  - [RenameTableIfExistsAsync](#renametableifexistsasync) - Rename existing table
  - [AlterTableCommentIfExistsAsync](#altertablecommentifexistsasync) - Change the comment of a table
  - [TruncateTableIfExistsAsync](#truncatetableifexistsasync) - Remove all data from table
- [Table Deletion](#table-deletion)
  - [DropTableIfExistsAsync](#droptableifexistsasync) - Drop table permanently

## Table Existence Checking

### DoesTableExistAsync

Check if a table exists in the database.

```csharp
// Check if table exists
bool exists = await connection.DoesTableExistAsync("app", "app_employees");

if (exists)
{
    Console.WriteLine("Table 'app_employees' already exists");
}
else
{
    Console.WriteLine("Table 'app_employees' does not exist");
    await connection.CreateTableIfNotExistsAsync(table);
}

// With transaction and cancellation
using var transaction = connection.BeginTransaction();
bool exists = await connection.DoesTableExistAsync(
    "app",
    "app_employees",
    tx: transaction,
    cancellationToken: cancellationToken
);
```

**Parameters:**

- `schemaName` - Schema containing the table
- `tableName` - Name of the table to check
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table exists, `false` otherwise

## Table Creation

### CreateTableIfNotExistsAsync

Create a table only if it doesn't already exist using a DmTable model.

```csharp
// Create table if it doesn't exist
bool created = await connection.CreateTableIfNotExistsAsync(table);

if (created)
{
    Console.WriteLine("Table 'app_employees' was created");
}
else
{
    Console.WriteLine("Table 'app_employees' already existed");
}
```

**Parameters:**

- `table` - DmTable model defining the table structure (includes SchemaName)
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table was created, `false` if it already existed

### CreateTablesIfNotExistsAsync

Create several tables. You can give them in any order, because DapperMatic adds the foreign keys last:

```csharp
await connection.CreateTablesIfNotExistsAsync([typeof(Order), typeof(Customer)]);
```

You can also pass `DmTable` models. To keep existing tables up to date with your models too, use the [migrator](../migrations).

### CreateTableIfNotExistsAsync (Individual Components)

Create a table using individual components for maximum flexibility.

```csharp
// Define table structure using individual components
var columns = new[]
{
    new DmColumn("EmployeeId", typeof(int)) { IsAutoIncrement = true },
    new DmColumn("FirstName", typeof(string)) { Length = 50, IsNullable = false },
    new DmColumn("LastName", typeof(string)) { Length = 50, IsNullable = false },
    new DmColumn("Email", typeof(string)) { Length = 255, IsNullable = false },
    new DmColumn("DepartmentId", typeof(int)),
    new DmColumn("HireDate", typeof(DateTime)) { DefaultExpression = "GETDATE()" },
    new DmColumn("IsActive", typeof(bool)) { DefaultExpression = "1" }
};

var primaryKey = new DmPrimaryKeyConstraint("PK_Employees", new[] { new DmOrderedColumn("EmployeeId") });

var checkConstraints = new[]
{
    new DmCheckConstraint(null, "CK_Employees_HireDate", "HireDate >= '1900-01-01'")
};

var defaultConstraints = new[]
{
    new DmDefaultConstraint("IsActive", "DF_Employees_IsActive", "1")
};

var uniqueConstraints = new[]
{
    new DmUniqueConstraint("UK_Employees_Email", new[] { new DmOrderedColumn("Email") })
};

var foreignKeyConstraints = new[]
{
    new DmForeignKeyConstraint("FK_Employees_Department",
        new[] { new DmOrderedColumn("DepartmentId") }, "Departments", new[] { new DmOrderedColumn("DepartmentId") })
};

var indexes = new[]
{
    new DmIndex("IX_Employees_LastName", new[] { new DmOrderedColumn("LastName") })
};

// Create table with all components
bool created = await connection.CreateTableIfNotExistsAsync(
    "app",
    "app_employees",
    columns,
    primaryKey,
    checkConstraints,
    defaultConstraints,
    uniqueConstraints,
    foreignKeyConstraints,
    indexes,
    tx: transaction,
    cancellationToken: cancellationToken
);
```

**Parameters:**

- `schemaName` - Schema to create the table in
- `tableName` - Name of the table to create
- `columns` - Array of DmColumn definitions
- `primaryKey` (optional) - Primary key constraint
- `checkConstraints` (optional) - Array of check constraints
- `defaultConstraints` (optional) - Array of default constraints
- `uniqueConstraints` (optional) - Array of unique constraints
- `foreignKeyConstraints` (optional) - Array of foreign key constraints
- `indexes` (optional) - Array of indexes
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table was created, `false` if it already existed

## Table Discovery

### GetTableNamesAsync (Names Only)

Retrieve a list of table names, with optional filtering.

```csharp
// Get all table names in schema
List<string> allTables = await connection.GetTableNamesAsync("app");
foreach (string tableName in allTables)
{
    Console.WriteLine($"Found table: {tableName}");
}

// Get table names with wildcard filter
List<string> appTables = await connection.GetTableNamesAsync("app", tableNameFilter: "app_*");
// Finds: app_employees, app_departments, app_logs, etc.

// Get tables with pattern matching
List<string> logTables = await connection.GetTableNamesAsync("app", tableNameFilter: "*log*");
// Finds: app_logs, error_logs, audit_log_entries, etc.
```

**Parameters:**

- `schemaName` - Schema to search for tables
- `tableNameFilter` (optional) - Wildcard pattern to filter table names (`*` = any characters, `?` = single character)
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `List<string>` - List of matching table names

### GetTablesAsync (Full Models)

Retrieve complete DmTable models for existing tables.

```csharp
// Get all tables with full structure information
List<DmTable> tables = await connection.GetTablesAsync("app");

foreach (var table in tables)
{
    Console.WriteLine($"Table: {table.TableName}");
    Console.WriteLine($"  Columns: {table.Columns.Count}");
    Console.WriteLine($"  Primary Key: {table.PrimaryKeyConstraint?.ConstraintName ?? "None"}");
    Console.WriteLine($"  Foreign Keys: {table.ForeignKeyConstraints.Count}");
    Console.WriteLine($"  Indexes: {table.Indexes.Count}");

    foreach (var column in table.Columns)
    {
        Console.WriteLine($"    {column.ColumnName}: {column.DotnetType?.Name}" +
                         $"{(column.IsNullable ? "" : " NOT NULL")}");
    }
}

// Get specific tables with pattern
List<DmTable> employeeTables = await connection.GetTablesAsync("hr", tableNameFilter: "employee*");

// With transaction
using var transaction = connection.BeginTransaction();
List<DmTable> tables = await connection.GetTablesAsync("app", tx: transaction);
```

**Parameters:**

- `schemaName` - Schema to search for tables
- `tableNameFilter` (optional) - Wildcard pattern to filter table names
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `List<DmTable>` - List of complete DmTable models

### GetTableAsync

Retrieve a single DmTable model for a specific table.

```csharp
// Get specific table structure
DmTable? table = await connection.GetTableAsync("app", "app_employees");

if (table != null)
{
    Console.WriteLine($"Table '{table.TableName}' has {table.Columns.Count} columns");

    // Access table structure
    var primaryKey = table.PrimaryKeyConstraint;
    var foreignKeys = table.ForeignKeyConstraints;
    var indexes = table.Indexes;

    // Find specific column
    var emailColumn = table.Columns.FirstOrDefault(c => c.ColumnName == "Email");
    if (emailColumn != null)
    {
        Console.WriteLine($"Email column max length: {emailColumn.Length}");
    }
}
else
{
    Console.WriteLine("Table not found");
}
```

**Parameters:**

- `schemaName` - Schema containing the table
- `tableName` - Name of the table to retrieve
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `DmTable?` - Complete table model, or `null` if table doesn't exist

### What a Table That You Read Contains

`GetTableAsync` and `GetTablesAsync` read everything that a model can have. You can create the same table again from the result, for example in another database:

```csharp
DmTable table = (await source.GetTableAsync("app", "projects"))!;
await target.CreateSchemaIfNotExistsAsync("app");
await target.CreateTableIfNotExistsAsync(table);
```

`DmTable.ProviderElements` has the parts that only one database has:

| Database | Provider elements |
|----------|-------------------|
| PostgreSQL | The enum types, domains and extensions that the table uses, row-level security, policies, exclusion constraints, and grants to roles other than the owner |
| SQL Server | The security policy, permissions, and a nonclustered primary key |
| MySQL and MariaDB | Filtered views, and permissions on the table and on these views |

The roles and functions that these elements use must exist in the target database, or it refuses the table. To copy the table without them, clear the list:

```csharp
table.ProviderElements.Clear();
```

A few things look different from the model that you wrote, or are missing:

- PostgreSQL and SQL Server store expressions in their own words. For example, `age > 0` can come back as `([age]>(0))`.
- A security policy on SQL Server that you created by hand calls your own function. Its condition is read as `EXISTS (SELECT 1 FROM [schema].[function]([column]))`.
- On MySQL and MariaDB, a unique constraint and a unique index are the same thing. An ordinary one is in both `UniqueConstraints` and `Indexes`.
- A column has a collation in the model only if it would get another one without it. See [Collations](../data-annotations#collations).
- MySQL, MariaDB and SQLite keep only the next number of an auto-incremented column. `AutoIncrementStart` is that number, so a table that you create from the model continues from there.
- Features that a model cannot describe are not read. Examples are partitions and a `DENY` on SQL Server.

#### Copying a table to another kind of database

The two databases can be of different kinds. `TranslateTo` translates a table for the other one: its types, and the SQL in its defaults, check constraints, generated columns and indexes.

```csharp
DmTable table = (await sqlServer.GetTableAsync("app", "projects"))!;
DmTableTranslation copy = table.TranslateTo(DbProviderType.PostgreSql);

foreach (DmUntranslatedPart part in copy.NotTranslated)
{
    Console.WriteLine(part);
}

await postgreSql.CreateTableIfNotExistsAsync(copy.Table);
```

For example, `(getdate())` becomes `(CURRENT_TIMESTAMP)`, and `([status]='b' OR [status]='a')` becomes `"status" IN ('b', 'a')`. The original table does not change. `TranslateTo` needs no connection. It does not copy rows, views or functions, and it lists the triggers of the table in `NotTranslated`.

DapperMatic does not guess. It leaves out what it does not know for certain, and lists it in `NotTranslated`:

| Property | Description |
|----------|-------------|
| `ElementType` | What the part is, such as `CheckConstraint` or `Index`. |
| `Name` | Its name. For a default, the name of the column. |
| `Sql` | The original SQL, so that you can write the part yourself. |
| `Reason` | Why DapperMatic did not translate it. |
| `IsLeftOut` | `true` if the new table does not have the part. `false` if it has the part in another form. |

These are translated:

- Comparisons, `AND`, `OR`, `NOT`, `IN`, `BETWEEN`, `IS NULL`, `LIKE`, `CASE`, and calculations.
- The current date and time, a new GUID, and values of any common type.
- Functions such as the length of a text, `UPPER`, `LOWER`, `TRIM`, `SUBSTRING`, `REPLACE`, `COALESCE`, `NULLIF`, `ABS`, `ROUND`, `FLOOR`, `CEILING`, and the year, month and day of a date.
- Joined texts, and casts that do the same in every database.

Each database has its own collations, so a column gets the default one of the new database, and `NotTranslated` lists the original one. To choose the collation, set it for the other database before you translate: `column.SetCollation(DbProviderType.PostgreSql, "C")`.

[Comments](../data-annotations#comments) go along, except to SQLite, and except those that are too long for the new database. `NotTranslated` lists them.

Auto-incremented columns keep their start and step if the new database supports them. MySQL and SQLite cannot auto-increment every column. If they cannot, the column becomes an ordinary one, and `NotTranslated` lists it. See [Auto-increment columns](../data-annotations#auto-increment-columns).

Some types and names change, and `NotTranslated` lists them:

- MySQL's `enum` and `set` become ordinary texts, and a `numeric` without a precision gets one.
- The names of constraints and indexes get shorter if they are too long. PostgreSQL allows 63 characters, MySQL 64, and SQL Server 128. DapperMatic does not change the names of tables and columns.
- SQL Server allows only one row with `NULL` in a unique constraint, and the other databases allow several. On SQL Server, the constraint becomes a unique index on the rows without `NULL`.

These are left out:

- Your own functions, regular expressions, `COLLATE`, and `LIKE` with `ESCAPE`.
- `LIKE` with letters, between PostgreSQL and SQLite. Only PostgreSQL distinguishes `A` from `a` in it.
- A generated column that uses another generated column, on PostgreSQL and SQL Server.
- A key of more than 3,072 bytes on MySQL. A character counts as 4 bytes.
- What only one database has, such as policies and [indexes for one database](../data-annotations#indexes-for-one-database).

If you wrote the model yourself, its columns do not tell which database its SQL is for. Pass that database too: `table.TranslateTo(DbProviderType.Sqlite, source: DbProviderType.SqlServer)`.

Some differences between databases remain:

- By default, SQL Server and MySQL compare texts without regard to case. PostgreSQL and SQLite do not, except in `LIKE` on SQLite. `UPPER` and `LOWER` change only the letters A to Z on SQLite.
- SQL Server does not count spaces at the end of a text in its length.
- MySQL before 8.0.13 accepts only fixed values and the current time as defaults. It refuses a table with another default, such as a new GUID.
- On PostgreSQL and SQLite, two tables cannot have an index with the same name. On SQL Server and MySQL they can, so you sometimes have to rename one.

#### Saving a table as JSON

To create a table in a database that you cannot reach directly, save the table as JSON. The JSON writer of .NET cannot write the .NET types of the columns, so add a converter:

```csharp
public class TypeConverter : JsonConverter<Type>
{
    public override Type? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        Type.GetType(reader.GetString()!);

    public override void Write(Utf8JsonWriter writer, Type value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.AssemblyQualifiedName);
}

var options = new JsonSerializerOptions { Converters = { new TypeConverter() } };
string json = JsonSerializer.Serialize(table, options);
DmTable copy = JsonSerializer.Deserialize<DmTable>(json, options)!;
```

Read only files that you trust, because the file decides which types are loaded. This converter does not save the parts that only one database has: `ProviderElements`, and the special features of [indexes for one database](../data-annotations#indexes-for-one-database).

## Table Modification

### RenameTableIfExistsAsync

Rename an existing table.

```csharp
// Rename table only if it exists
bool renamed = await connection.RenameTableIfExistsAsync("app", "app_employees", "app_staff");

if (renamed)
{
    Console.WriteLine("Table was renamed successfully");
}
else
{
    Console.WriteLine("Table did not exist");
}

// With transaction
using var transaction = connection.BeginTransaction();
bool renamed = await connection.RenameTableIfExistsAsync(
    "app",
    "old_table_name",
    "new_table_name",
    tx: transaction
);
```

**Parameters:**

- `schemaName` - Schema containing the table
- `currentTableName` - Current name of the table
- `newTableName` - New name for the table
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table was renamed, `false` if it didn't exist

### AlterTableCommentIfExistsAsync

Change the [comment](../data-annotations#comments) of a table.

```csharp
await connection.AlterTableCommentIfExistsAsync("app", "orders", "Orders from the web shop");

// Or name the table by its model class
await connection.AlterTableCommentIfExistsAsync<Order>("Orders from the web shop");

// Remove the comment
await connection.AlterTableCommentIfExistsAsync("app", "orders", null);
```

**Parameters:**
- `schemaName` - Schema containing the table
- `tableName` - Name of the table
- `comment` - New comment, or `null` to remove it
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if the table exists and now has the comment, `false` if it doesn't exist. On SQLite, always `false`, because SQLite has no comments. `connection.SupportsComments()` tells whether the database has them.

### TruncateTableIfExistsAsync

Remove all data from a table while preserving its structure.

```csharp
// Truncate table only if it exists
bool truncated = await connection.TruncateTableIfExistsAsync("app", "app_logs");

if (truncated)
{
    Console.WriteLine("Table was truncated successfully");
}
else
{
    Console.WriteLine("Table did not exist");
}

// Batch truncate multiple tables
var tablesToTruncate = new[] { "app_logs", "app_temp_data", "app_cache" };
foreach (var tableName in tablesToTruncate)
{
    bool wasTruncated = await connection.TruncateTableIfExistsAsync("app", tableName);
    Console.WriteLine($"Table '{tableName}': {(wasTruncated ? "Truncated" : "Not found")}");
}
```

**Parameters:**

- `schemaName` - Schema containing the table
- `tableName` - Name of the table to truncate
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table was truncated, `false` if it didn't exist

SQLite has no `TRUNCATE`. DapperMatic drops the table and creates it again, with its indexes and triggers.

## Table Deletion

### DropTableIfExistsAsync

Delete a table and all its data permanently.

```csharp
// Drop table only if it exists
bool dropped = await connection.DropTableIfExistsAsync("app", "old_table");

if (dropped)
{
    Console.WriteLine("Table was dropped successfully");
}
else
{
    Console.WriteLine("Table did not exist");
}

// Batch drop multiple tables (order matters for foreign key dependencies)
var tablesToDrop = new[] { "app_order_items", "app_orders", "app_customers" };
foreach (var tableName in tablesToDrop)
{
    bool wasDropped = await connection.DropTableIfExistsAsync("app", tableName);
    Console.WriteLine($"Table '{tableName}': {(wasDropped ? "Dropped" : "Not found")}");
}
```

**Parameters:**

- `schemaName` - Schema containing the table
- `tableName` - Name of the table to drop
- `tx` (optional) - Database transaction
- `cancellationToken` (optional) - Cancellation token

**Returns:** `bool` - `true` if table was dropped, `false` if it didn't exist

On SQL Server, you can also drop a temporal table. DapperMatic turns off its versioning first. The history table stays, as an ordinary table. Drop it separately if you do not need it.

## Practical Examples

### Table Migration Pattern

```csharp
public async Task MigrateTableStructureAsync(IDbConnection connection, string schema, string tableName)
{
    using var transaction = connection.BeginTransaction();
    try
    {
        // Get current table structure
        var currentTable = await connection.GetTableAsync(schema, tableName, tx: transaction);
        if (currentTable == null)
        {
            throw new InvalidOperationException($"Table {schema}.{tableName} does not exist");
        }

        // Create backup table
        var backupTableName = $"{tableName}_backup_{DateTime.UtcNow:yyyyMMddHHmmss}";
        await connection.RenameTableIfExistsAsync(schema, tableName, backupTableName, tx: transaction);

        // Create new table with updated structure
        var newTable = CreateUpdatedTableStructure(currentTable);
        await connection.CreateTableIfNotExistsAsync(newTable, tx: transaction);

        // Migrate data (implementation depends on changes)
        await MigrateTableDataAsync(connection, schema, backupTableName, tableName, transaction);

        // Drop backup table if migration successful
        await connection.DropTableIfExistsAsync(schema, backupTableName, tx: transaction);

        transaction.Commit();
    }
    catch
    {
        transaction.Rollback();
        throw;
    }
}
```

### Table Dependency Analysis

```csharp
public async Task<Dictionary<string, List<string>>> AnalyzeTableDependenciesAsync(
    IDbConnection connection, string schema)
{
    var dependencies = new Dictionary<string, List<string>>();
    var tables = await connection.GetTablesAsync(schema);

    foreach (var table in tables)
    {
        var referencedTables = new List<string>();

        foreach (var fk in table.ForeignKeyConstraints)
        {
            var referencedTable = $"{fk.ReferencedSchemaName ?? fk.SchemaName}.{fk.ReferencedTableName}";
            referencedTables.Add(referencedTable);
        }

        dependencies[table.TableName] = referencedTables;
    }

    return dependencies;
}

// Usage
var dependencies = await AnalyzeTableDependenciesAsync(connection, "app");
foreach (var (table, deps) in dependencies)
{
    Console.WriteLine($"Table '{table}' depends on:");
    foreach (var dep in deps)
    {
        Console.WriteLine($"  - {dep}");
    }
}
```

### Bulk Table Operations

```csharp
public async Task CreateTablesFromModelsAsync(IDbConnection connection,
    string schema, params DmTable[] tables)
{
    using var transaction = connection.BeginTransaction();
    try
    {
        // Create tables in dependency order
        var sortedTables = SortTablesByDependencies(tables);

        foreach (var table in sortedTables)
        {
            bool created = await connection.CreateTableIfNotExistsAsync(
                table, tx: transaction);

            Console.WriteLine($"Table '{table.TableName}': {(created ? "Created" : "Already exists")}");
        }

        transaction.Commit();
    }
    catch
    {
        transaction.Rollback();
        throw;
    }
}

// Clean up test tables
public async Task CleanupTestTablesAsync(IDbConnection connection, string schema)
{
    var allTables = await connection.GetTableNamesAsync(schema);
    var testTables = allTables.Where(t =>
        t.StartsWith("test_") ||
        t.EndsWith("_test") ||
        t.Contains("temp")).ToList();

    Console.WriteLine($"Found {testTables.Count} test tables to clean up");

    foreach (var tableName in testTables.AsEnumerable().Reverse()) // Reverse for foreign key dependencies
    {
        bool dropped = await connection.DropTableIfExistsAsync(schema, tableName);
        if (dropped)
        {
            Console.WriteLine($"Cleaned up table: {tableName}");
        }
    }
}
```

### Table Structure Comparison

```csharp
public async Task<bool> CompareTableStructuresAsync(IDbConnection connection,
    string schema, string table1, string table2)
{
    var table1Model = await connection.GetTableAsync(schema, table1);
    var table2Model = await connection.GetTableAsync(schema, table2);

    if (table1Model == null || table2Model == null)
    {
        return false;
    }

    // Compare column count
    if (table1Model.Columns.Count != table2Model.Columns.Count)
    {
        Console.WriteLine($"Column count differs: {table1Model.Columns.Count} vs {table2Model.Columns.Count}");
        return false;
    }

    // Compare each column
    for (int i = 0; i < table1Model.Columns.Count; i++)
    {
        var col1 = table1Model.Columns[i];
        var col2 = table2Model.Columns[i];

        if (!CompareColumns(col1, col2))
        {
            Console.WriteLine($"Column '{col1.ColumnName}' differs from '{col2.ColumnName}'");
            return false;
        }
    }

    // Compare constraints and indexes
    return CompareConstraints(table1Model, table2Model) &&
           CompareIndexes(table1Model, table2Model);
}
```

Table methods provide the core functionality for managing table structures in your database, supporting everything from simple table creation to complex migration scenarios across all supported database providers.
