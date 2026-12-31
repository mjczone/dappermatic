# Data Annotations

DapperMatic provides comprehensive data annotation attributes that allow you to define database schema directly on your C# classes and properties. These attributes work with the factory methods to automatically generate `DmTable` and `DmView` objects from your annotated classes.

::: warning
**Important Note**: These data annotations are used **only for DDL (Data Definition Language) operations** such as creating tables, columns, and constraints. They are **not used by Dapper's query methods** (`QueryAsync`, `ExecuteAsync`, etc.) for mapping database results to object properties. Dapper uses its own mapping conventions for queries. While other libraries provide attribute-based query mapping, and we may add this capability in the future, DapperMatic's primary focus is DDL schema management at this time.
:::

## Overview

Data annotations provide a declarative way to define your database schema using attributes. Here's how they work with DapperMatic's factory methods:

### Table Generation Example

```csharp
[DmTable("dbo", "app_users")]
[DmIndex(columnNames: new[] { "Email" }, isUnique: true, indexName: "IX_Users_Email")]
public class User
{
    [DmColumn("user_id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("email", length: 200)]
    public string Email { get; set; }

    [DmColumn("full_name", length: 100)]
    public string FullName { get; set; }

    [DmColumn("created_at", defaultExpression: "GETDATE()")]
    public DateTime CreatedAt { get; set; }
}

// Generate a DmTable from the annotated class
DmTable userTable = DmTableFactory.GetTable(typeof(User));

// Create the table in your database
await connection.CreateTableIfNotExistsAsync(userTable);
```

### View Generation Example

```csharp
[DmView(@"
    SELECT 
        u.user_id,
        u.email,
        u.full_name,
        COUNT(o.order_id) as OrderCount
    FROM {schema}.app_users u
    LEFT JOIN {schema}.orders o ON u.user_id = o.user_id
    WHERE u.created_at >= DATEADD(month, -1, GETDATE())
    GROUP BY u.user_id, u.email, u.full_name",
    schemaName: "dbo",
    viewName: "vw_recent_users")]
public class RecentUserSummary
{
    public int UserId { get; set; }
    public string Email { get; set; }
    public string FullName { get; set; }
    public int OrderCount { get; set; }
}

// Generate a DmView from the annotated class
DmView recentUsersView = DmViewFactory.GetView(typeof(RecentUserSummary));

// Create the view in your database
await connection.CreateViewIfNotExistsAsync(recentUsersView);
```

### Why Use Annotations?

This approach offers several key benefits:

- **Code-first development** - Define schema alongside your domain models
- **Type safety** - Compile-time validation of your schema definitions
- **Maintainability** - Schema and code stay in sync
- **IntelliSense support** - Full IDE support with parameter hints
- **Automatic generation** - Factory methods convert your classes into DapperMatic models
- **Database creation** - Generated models work directly with DapperMatic's DDL methods

## Getting Started Without Annotations

DapperMatic can work with plain C# classes (POCOs) without any annotations using its built-in convention-based mapping. Let's start with a simple example:

```csharp
// A plain C# class without any annotations
public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }
}

// Generate a DmTable from the plain class
DmTable table = DmTableFactory.GetTable(typeof(Customer));

// What DapperMatic infers by convention:
// - Table name: "Customer" (class name)
// - Column names: "Id", "Name", "Email", "CreatedAt", "IsActive" (property names)
// - Data types: Mapped from C# types (int → INT, string → NVARCHAR, etc.)
// - Nullability: Reference types nullable, value types not nullable
// - Primary key: "Id" property (by convention)
// - Auto-increment: "Id" property if it's an integer type
```

This works great for simple scenarios, but you might want more control over your database schema. Here's where annotations become valuable:

### Why Use Annotations?

**1. Explicit Control Over Naming**
```csharp
// Without annotations - uses C# naming
public class Customer  // → "Customer" table
{
    public string Name { get; set; }  // → "Name" column
}

// With annotations - uses database naming conventions
[DmTable("dbo", "customers")]  // → "dbo.customers" table
public class Customer
{
    [DmColumn("customer_name")]  // → "customer_name" column
    public string Name { get; set; }
}
```

**2. Precise Data Type Specifications**
```csharp
// Without annotations - uses default mappings
public string Email { get; set; }  // → NVARCHAR(MAX) or similar

// With annotations - precise control
[DmColumn(length: 200, isNullable: false)]  // → NVARCHAR(200) NOT NULL
public string Email { get; set; }
```

**3. Database Constraints and Relationships**
```csharp
// Without annotations - basic table structure only
public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }  // Just a column
    public decimal Total { get; set; }
}

// With annotations - full constraint definitions
public class Order
{
    [DmColumn(isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmForeignKeyConstraint(referencedType: typeof(Customer), referencedColumnNames: new[] { "Id" },
                           constraintName: "FK_Orders_Customers")]
    public int CustomerId { get; set; }

    [DmColumn(precision: 10, scale: 2)]
    [DmCheckConstraint("Total > 0", "CK_Orders_Total_Positive")]
    public decimal Total { get; set; }
}
```

**4. Performance Optimizations**
```csharp
// Without annotations - no indexes created
public class Customer
{
    public string Email { get; set; }  // No index
}

// With annotations - strategic indexing
public class Customer
{
    [DmIndex(isUnique: true, indexName: "IX_Customers_Email")]
    public string Email { get; set; }  // Unique index for fast lookups
}
```

The key insight is that **annotations make your intentions explicit** to both DapperMatic and future developers. They bridge the gap between your C# domain model and the precise database schema you need in production.

## Supported Standard Annotations

DapperMatic recognizes and supports many well-known .NET annotations, making it easy to work with existing codebases and popular ORMs. This allows for gradual migration and interoperability.

### System.ComponentModel.DataAnnotations

DapperMatic understands these standard .NET validation and schema attributes:

```csharp
public class Product
{
    [Key]  // Recognized as primary key
    public int Id { get; set; }

    [Required]  // Makes column NOT NULL
    [StringLength(100)]  // Sets column length to 100
    public string Name { get; set; }

    [MaxLength(500)]  // Alternative to StringLength
    public string? Description { get; set; }

    // Both StringLength and MaxLength are supported for setting column lengths
}
```

**Supported Attributes:**
- `[Key]` - Marks property as primary key
- `[Required]` - Makes column non-nullable (overrides C# nullability)
- `[StringLength(length)]` - Sets maximum string length
- `[MaxLength(length)]` - Alternative way to set maximum length

### System.ComponentModel.DataAnnotations.Schema

Entity Framework attributes are also recognized:

```csharp
[Table("products", Schema = "catalog")]  // Table name and schema
public class Product
{
    [Column("product_id")]  // Column name mapping
    public int Id { get; set; }

    [Column("product_name")]
    public string Name { get; set; }

    [ForeignKey(nameof(Category))]  // Basic foreign key support
    public int CategoryId { get; set; }

    [NotMapped]  // Exclude from database mapping
    public string ComputedValue => $"{Name} - {Id}";

    [InverseProperty("Products")]  // Navigation property hint
    public Category Category { get; set; }
}
```

**Supported Attributes:**
- `[Table(name, Schema = "schema")]` - Specifies table name and schema
- `[Column("column_name")]` - Maps property to specific column name
- `[ForeignKey("reference")]` - Defines foreign key relationships
- `[NotMapped]` - Excludes properties from database mapping
- `[InverseProperty("property")]` - Provides navigation hints

### Microsoft.EntityFrameworkCore Attributes

Modern Entity Framework Core annotations are supported:

```csharp
public class User
{
    // EF Core Index attribute support
    [Index(IsUnique = true, Name = "IX_Users_Email")]
    public string Email { get; set; }
}
```

**Supported Attributes:**
- `[Index]` - Creates database indexes with unique and naming options

### ServiceStack.OrmLite Attributes

DapperMatic recognizes ServiceStack annotations for easy migration:

```csharp
// ServiceStack style annotations (referenced by name, not directly)
[Alias("app_users")]  // Table name mapping
[Schema("dbo")]       // Schema specification
public class User
{
    [PrimaryKey]      // Primary key designation
    [Alias("user_id")] // Column name mapping
    public int Id { get; set; }

    [Required]        // Non-nullable column
    [Alias("username")]
    public string Name { get; set; }

    [Ignore]          // Exclude from mapping
    public string TempValue { get; set; }
}
```

**Supported Attributes (by reflection):**
- `[Alias("name")]` - Maps to table or column names
- `[Schema("name")]` - Specifies database schema
- `[PrimaryKey]` - Marks primary key columns
- `[Required]` - Makes columns non-nullable
- `[Ignore]` - Excludes properties from mapping

### Mixed Framework Example

You can use multiple annotation styles together - DapperMatic will recognize them all:

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

[Table("orders", Schema = "sales")]  // EF Core style
public class Order
{
    [Key]  // Standard .NET
    [DmColumn(isAutoIncrement: true)]  // DapperMatic specific
    public int Id { get; set; }

    [Required]  // Standard .NET  
    [StringLength(50)]  // Standard .NET
    [DmIndex(indexName: "IX_Orders_OrderNumber")]  // DapperMatic specific
    public string OrderNumber { get; set; }

    [Column("customer_id")]  // EF Core
    [ForeignKey(nameof(Customer))]  // EF Core
    [DmForeignKeyConstraint(referencedType: typeof(Customer), referencedColumnNames: new[] { "Id" })]  // DapperMatic specific
    public int CustomerId { get; set; }

    [NotMapped]  // EF Core
    public Customer Customer { get; set; }
}
```

### Why Support Multiple Annotation Styles?

**1. Migration Path**
```csharp
// Start with existing EF Core model
[Table("users")]
public class User
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(100)]
    public string Name { get; set; }
}

// Gradually add DapperMatic-specific features
[Table("users")]
[DmCheckConstraint("LEN(Name) > 0", "CK_Users_Name_NotEmpty")]  // Add business rules
public class User
{
    [Key]
    [DmColumn(isAutoIncrement: true)]  // More explicit control
    public int Id { get; set; }
    
    [Required]
    [StringLength(100)]
    [DmIndex(isUnique: true)]  // Add performance optimizations
    public string Name { get; set; }
}
```

**2. Team Flexibility**
Teams can use familiar annotations while gaining DapperMatic's DDL capabilities.

**3. Existing Codebase Integration**
Works with established Entity Framework, ServiceStack, or plain .NET models.

### Annotation Precedence

When multiple annotations specify the same information, DapperMatic follows this precedence:

1. **DapperMatic-specific attributes** (highest priority)
2. **Entity Framework attributes**
3. **Standard .NET attributes**
4. **ServiceStack attributes** (lowest priority)
5. **Convention-based mapping** (fallback)

```csharp
public class Example
{
    [Column("ef_name")]           // EF Core: "ef_name"
    [DmColumn("dm_name")]         // DapperMatic: "dm_name" (wins)
    public string Name { get; set; }  // Result: column named "dm_name"
}
```

## Table and View Annotations

### DmTableAttribute

Defines the table name and schema for a class.

```csharp
[DmTable("dbo", "Users")]
public class User
{
    public int Id { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
}

// Generate DmTable from the annotated class
DmTable table = DmTableFactory.GetTable(typeof(User));
```

**Parameters:**
- `schemaName` (optional) - The database schema name
- `tableName` (optional) - The table name (defaults to class name)
- `comment` (optional) - Text that the database keeps with the table (see [Comments](#comments))

**Usage Patterns:**
```csharp
// Schema and table name specified
[DmTable("dbo", "app_users")]
public class User { }

// Only schema specified (uses class name as table)
[DmTable("dbo")]
public class Users { }

// Only table name specified (no schema)
[DmTable(tableName: "users")]
public class User { }

// Use class name for table, no schema
[DmTable]
public class Users { }
```

### DmViewAttribute

Defines a database view with its SQL definition.

```csharp
[DmView(@"
    SELECT 
        u.Id,
        u.Username,
        u.Email,
        u.CreatedAt
    FROM {schema}.Users u
    WHERE u.IsActive = 1", 
    schemaName: "dbo", 
    viewName: "ActiveUsers")]
public class ActiveUserView
{
    public int Id { get; set; }
    public string Username { get; set; }
    public string Email { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Generate DmView from the annotated class
DmView view = DmViewFactory.GetView(typeof(ActiveUserView));
```

**Parameters:**
- `definition` (required) - SQL definition for the view (`{schema}` stands for the schema of the view)
- `schemaName` (optional) - The database schema name
- `viewName` (optional) - The view name (defaults to class name)

Do not use SQL comments in the definition. DapperMatic refuses them.

The view methods accept the class directly, such as `CreateViewIfNotExistsAsync<ActiveUserView>()`. To let the migrator create and update the view, [register it](./migrations#views-functions-and-sequences).

### DmSequenceAttribute

Describes a [sequence](./extension-methods/sequence-methods) with a class:

```csharp
[DmSequence("app", "invoice_numbers", startValue: 1000)]
public class InvoiceNumbers { }
```

### Functions

Describes a function with a class. Functions differ too much between databases to share one description, so each database has its own attribute. Put more than one on a class to create the same function on several databases:

```csharp
[DmPostgreSqlFunction("full_name", "text", "SELECT a || ' ' || b", parameters: "a text, b text")]
[DmSqlServerFunction("full_name", "nvarchar(200)", "RETURN @a + N' ' + @b", parameters: "@a nvarchar(99), @b nvarchar(99)")]
[DmMySqlFunction("full_name", "varchar(200)", "RETURN CONCAT(a, ' ', b)", parameters: "a varchar(99), b varchar(99)", isDeterministic: true)]
public class FullName { }
```

See the methods for [PostgreSQL](./extension-methods/postgresql-methods#functions), [SQL Server](./extension-methods/sql-server-methods#functions) and [MySQL](./extension-methods/mysql-methods#functions) for the details. SQLite has no functions in the database.

### Materialized Views on PostgreSQL

`[DmPostgreSqlMaterializedView]` describes a view that stores its rows. See [Materialized views](./extension-methods/postgresql-methods#materialized-views).

## Column Annotations

### DmColumnAttribute

The most comprehensive attribute for defining column properties.

```csharp
public class Product
{
    [DmColumn("product_id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }

    [DmColumn("product_name", length: 100)]
    public string Name { get; set; }

    [DmColumn("description", length: 500, isNullable: true)]
    public string? Description { get; set; }

    [DmColumn("price", precision: 10, scale: 2)]
    public decimal Price { get; set; }

    [DmColumn("category_id", isForeignKey: true,
              referencedTableName: "Categories",
              referencedColumnName: "Id")]
    public int CategoryId { get; set; }

    [DmColumn("created_at", defaultExpression: "GETDATE()")]
    public DateTime CreatedAt { get; set; }

    [DmColumn("is_active", defaultExpression: "1")]
    public bool IsActive { get; set; }
}
```

**Key Parameters:**
- `columnName` - Database column name
- `providerDataType` - Specific database type, e.g. `"nvarchar(100)"` or
  `"{sqlserver:nvarchar(100),postgresql:varchar(100)}"` (see
  [Provider-Specific Data Types](#provider-specific-data-types))
- `length` - Maximum length for strings/binary data
- `precision` - Total digits for numeric types
- `scale` - Decimal places for numeric types
- `isNullable` - Whether column allows NULL (**defaults to `false`** - see the note below)
- `isPrimaryKey` - Whether column is part of primary key
- `isAutoIncrement` - Whether column auto-increments (see [Auto-increment columns](#auto-increment-columns))
- `autoIncrementStart` - First number of an auto-incremented column (default: 1)
- `autoIncrementStep` - Difference between two numbers of an auto-incremented column (default: 1)
- `comment` - Text that the database keeps with the column (see [Comments](#comments))
- `isUnique` - Whether column has unique constraint
- `isUnicode` - Set to `false` to create `varchar` instead of `nvarchar` on SQL Server. If you omit it, the database's default applies
- `isIndexed` - Whether to create an index
- `checkExpression` - Check constraint expression
- `defaultExpression` - Default value expression
- `generatedExpression` - Expression that the database calculates the column from (see [Generated columns](#generated-columns))
- `isStored` - Whether the database stores the values of a generated column
- `collation` - How the database compares and sorts the text (see [Collations](#collations))
- `isForeignKey` - Whether column is a foreign key
- `referencedTableName` - Referenced table for foreign keys
- `referencedSchemaName` - Schema of the referenced table. Omit it if it is the table's own schema
- `referencedColumnName` - Referenced column for foreign keys
- `onDelete` / `onUpdate` - Foreign key actions

::: warning `isNullable` defaults to `false`
If a property has a `[DmColumn]` attribute, DapperMatic ignores the .NET type's nullability. It uses `isNullable` from the attribute, which defaults to `false`. To allow nulls, set `isNullable: true`:

```csharp
public string? Description { get; set; }                        // nullable column

[DmColumn("description", length: 500)]
public string? Description { get; set; }                        // NOT NULL - the attribute wins

[DmColumn("description", length: 500, isNullable: true)]
public string? Description { get; set; }                        // nullable, as intended
```

If a property has no `[DmColumn]` attribute, DapperMatic uses the .NET type's nullability.
:::

### Provider-Specific Data Types

Use the `providerDataType` parameter to specify database-specific types:

```csharp
public class Document
{
    // Different types for different providers
    [DmColumn("content", 
              providerDataType: "{sqlserver:nvarchar(max),mysql:longtext,postgresql:text,sqlite:text}")]
    public string Content { get; set; }

    // JSON column support
    [DmColumn("metadata", 
              providerDataType: "{sqlserver:nvarchar(max),mysql:json,postgresql:jsonb,sqlite:text}")]
    public string Metadata { get; set; }

    // UUID/GUID handling
    [DmColumn("document_id", 
              providerDataType: "{sqlserver:uniqueidentifier,mysql:char(36),postgresql:uuid,sqlite:text}")]
    public Guid DocumentId { get; set; }
}
```

#### Type names without a provider prefix

If your application uses only one database, you can write the type name without a provider:

```csharp
public class Document
{
    // PostgreSQL uses jsonb. Other databases do not have this type and ignore it.
    [DmColumn("metadata", providerDataType: "jsonb")]
    public Dictionary<string, string> Metadata { get; set; } = new();
}
```

Every database that has this type uses it. Any other database uses the default type for the .NET property. For example, `providerDataType: "nvarchar"` creates an `nvarchar` column on SQL Server and SQLite, and a `character varying` column on PostgreSQL.

Follow these rules:

- **Specify only one type name.** DapperMatic ignores a name without a provider if you combine it with others, as in `"{mysql:int,jsonb,sqlserver:int}"`.
- **Use only numbers in parentheses.** `"varchar(100)"` and `"decimal(10,2)"` work, but `"nvarchar(max)"` does not. Use `"{sqlserver:nvarchar(max)}"` instead.

If your models run on more than one database, use the `{provider:type}` form. It guarantees the type on each database.

::: warning DapperMatic does not report spelling mistakes
If you write `{postgresql=jsonb}` instead of `{postgresql:jsonb}`, DapperMatic does not recognize the type. It uses the default type and does not show an error.
:::

### DmIgnoreAttribute

Excludes properties from database mapping.

```csharp
public class User
{
    public int Id { get; set; }
    
    [DmColumn("username")]
    public string Username { get; set; }
    
    // This property won't be included in the database table
    [DmIgnore]
    public string FullName => $"{FirstName} {LastName}";
    
    [DmIgnore]
    public List<Order> Orders { get; set; } = new();
}
```

## Constraint Annotations

### DmPrimaryKeyConstraintAttribute

Defines primary key constraints at the class or property level.

```csharp
// Single column primary key on property
public class User
{
    [DmPrimaryKeyConstraint(constraintName: "PK_Users")]
    public int Id { get; set; }
}

// Composite primary key on class
[DmPrimaryKeyConstraint(new[] { "UserId", "RoleId" }, "PK_UserRoles")]
public class UserRole
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
}

// The column attribute declares the primary key.
// The class attribute only gives it a name.
[DmPrimaryKeyConstraint(constraintName: "PK_Accounts")]
public class Account
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }
}
```

::: warning MySQL and MariaDB ignore primary key constraint names
MySQL and MariaDB always name the primary key `PRIMARY`. When DapperMatic reads the table, it returns a generated name in the form `pk_{table}_{columns}`. The other databases keep the name that you choose.
:::

### DmForeignKeyConstraintAttribute

Defines foreign key relationships.

```csharp
// Foreign key on property with type reference
public class Order
{
    [DmForeignKeyConstraint(
        referencedType: typeof(User),
        referencedColumnNames: new[] { "Id" },
        constraintName: "FK_Orders_Users",
        onDelete: DmForeignKeyAction.Cascade)]
    public int UserId { get; set; }
}

// Foreign key on class with explicit table name
[DmForeignKeyConstraint(
    sourceColumnNames: new[] { "CategoryId" },
    referencedTableName: "Categories",
    referencedColumnNames: new[] { "Id" },
    constraintName: "FK_Products_Categories")]
public class Product
{
    public int CategoryId { get; set; }
}

// Foreign key to a table in another schema
[DmTable("crm", "customers")]
public class Customer
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }
}

[DmTable("sales", "orders")]
public class Order
{
    [DmColumn("customer_id")]
    [DmForeignKeyConstraint(referencedType: typeof(Customer), referencedColumnNames: new[] { "id" })]
    public int CustomerId { get; set; } // references crm.customers
}
```

**The referenced schema:**
- If you use `referencedType`, DapperMatic uses the schema of that model. If that model has no schema, DapperMatic uses the database's default schema.
- If you use `referencedTableName`, DapperMatic uses the schema of the table that has the foreign key. To use another schema, set `referencedSchemaName`.

**Foreign Key Actions:**
- `NoAction` - No action (default)
- `Restrict` - Prevent the action
- `Cascade` - Cascade the action
- `SetNull` - Set to NULL

### DmUniqueConstraintAttribute

Creates unique constraints on single or multiple columns.

```csharp
// Single column unique constraint
public class User
{
    [DmUniqueConstraint(constraintName: "UQ_Users_Email")]
    public string Email { get; set; }
}

// Multi-column unique constraint on class
[DmUniqueConstraint(new[] { "FirstName", "LastName", "DateOfBirth" }, "UQ_Users_Natural")]
public class User
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public DateTime DateOfBirth { get; set; }
}
```

A unique constraint does **not** make its columns `NOT NULL`. A nullable column in a unique constraint stays nullable. SQL Server allows one null in a unique column. The other databases allow many:

```csharp
[DmUniqueConstraint(new[] { "phone_number" }, "UQ_Users_Phone")]
public class User
{
    [DmColumn("phone_number", length: 20, isNullable: true)]
    public string? PhoneNumber { get; set; }   // remains nullable
}
```

### DmCheckConstraintAttribute

Defines business rule constraints.

```csharp
public class Product
{
    [DmCheckConstraint("Price > 0", "CK_Products_Price_Positive")]
    public decimal Price { get; set; }
}

// Class-level check constraint
[DmCheckConstraint("Age >= 0 AND Age <= 150", "CK_Users_Age_Valid")]
public class User
{
    public int Age { get; set; }
}
```

### DmDefaultConstraintAttribute

Provides default values for columns.

```csharp
public class User
{
    [DmDefaultConstraint("GETDATE()", "DF_Users_CreatedAt")]
    public DateTime CreatedAt { get; set; }

    [DmDefaultConstraint("1", "DF_Users_IsActive")]
    public bool IsActive { get; set; }

    [DmDefaultConstraint("NEWID()", "DF_Users_Id")]
    public Guid Id { get; set; }
}
```

## Auto-Increment Columns

The database gives each new row the next number of an auto-incremented column. By default, the numbers start at 1 and increase by 1. You can change both:

```csharp
[DmTable("app", "orders")]
public class Order
{
    // 1000, 1010, 1020, ...
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true, autoIncrementStart: 1000, autoIncrementStep: 10)]
    public int Id { get; set; }
}
```

An auto-incremented column never allows nulls. Not every database supports the same things:

| | PostgreSQL | SQL Server | MySQL, MariaDB | SQLite |
|---|---|---|---|---|
| Start | ✅ | ✅ | From 1 up. DapperMatic ignores a lower start. | From 1 up. DapperMatic ignores a lower start. |
| Step | ✅ | ✅ | ❌ Ignored | ❌ Ignored |
| Which columns | Any | Any | Only the first column of a key or an index | Only a column that is the whole primary key |
| More than one in a table | ✅ | ❌ | ❌ | ❌ |

If the database cannot auto-increment the column, DapperMatic throws an exception and does not create the table.

If you add an auto-incremented column to a table with rows, those rows get numbers too. On PostgreSQL, a column with the type `serial` gives them numbers from 1, and uses your start only for new rows. To avoid duplicate numbers, do not use `serial` there.

::: info Existing columns
DapperMatic does not change the numbering of an existing column. If it differs from the model, [reconciliation](./extension-methods/reconciliation-methods) reports it as drift. MySQL, MariaDB and SQLite keep only the next number, so DapperMatic cannot compare the start there.
:::

## Generated Columns

The database calculates the values of a generated column from other columns of the same row. SQL Server calls it a *computed column*. Set `generatedExpression`:

```csharp
[DmTable("app", "order_lines")]
public class OrderLine
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("price", precision: 10, scale: 2)]
    public decimal Price { get; set; }

    [DmColumn("quantity")]
    public int Quantity { get; set; }

    [DmColumn("total", precision: 12, scale: 2, generatedExpression: "price * quantity", isStored: true)]
    public decimal Total { get; set; }
}
```

Your code can read the column, but not write it. Leave it out of your `INSERT` and `UPDATE` statements.

By default, the database calculates the value each time you read it. With `isStored: true`, it saves the value and calculates it again when the row changes.

A generated column cannot have a default, and cannot be auto-incremented.

The databases do not support the same things. DapperMatic uses what the database supports:

| | PostgreSQL | SQL Server | MySQL | MariaDB | SQLite |
|---|---|---|---|---|---|
| Not stored | From version 18. Earlier versions store the values. | ✅ | ✅ | ✅ | ✅ |
| Stored | ✅ | ✅ | ✅ | ✅ | ✅ |
| Column type | From the model | **From the expression** | From the model | From the model | From the model |
| `NOT NULL` | ✅ | Only if stored | ✅ | ❌ Always allows nulls | ✅ |

::: warning SQL Server
SQL Server ignores the type, length and precision in your model. To choose the type, write it in the expression: `CAST(price * quantity AS decimal(12,2))`.
:::

If the databases need different expressions, use a `DmColumn` with [`GeneratedExpressionFunc`](./models#dmcolumn). To change an expression later, see [Changing a generated column](./migrations#changing-a-generated-column).

## Collations

A collation decides how a database compares and sorts text. For example, it decides whether `anna` and `ANNA` are the same. Each database has its own collations, so name one for each database that you use:

```csharp
[DmTable("app", "users")]
public class User
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("code", length: 20, collation: "{sqlserver:Latin1_General_BIN2,postgresql:C,mysql:utf8mb4_bin,sqlite:NOCASE}")]
    public string Code { get; set; } = string.Empty;
}
```

If you use only one database, you can write only the name: `collation: "utf8mb4_bin"`.

If you do not name a collation, the column gets the default one:

| Database | Default collation of a new column |
|---|---|
| SQL Server | The default of the database |
| PostgreSQL | The default of the database |
| MySQL, MariaDB | `utf8mb4_unicode_ci`. DapperMatic creates every table with it. |
| SQLite | `BINARY` |

Some databases have special rules:

- **PostgreSQL:** To name the schema of a collation, use double quotes: `"\"app\".\"my_collation\""`. Uppercase and lowercase letters are different.
- **SQL Server:** A generated column takes its collation from the expression. Write `COLLATE` in the expression instead.
- **MySQL, MariaDB:** The collation also decides the character set. `latin1_bin` creates a `latin1` column.

To change a collation later, see [Changing a collation](./migrations#changing-a-collation).

## Comments

A comment is a text that the database keeps with a table or a column. Database tools show it, so people who do not see your code know what the data means:

```csharp
[DmTable("app", "orders", comment: "Orders from the web shop")]
public class Order
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("total", comment: "Total in euros, with tax")]
    public decimal Total { get; set; }
}
```

| Database | Where the comment is | Longest comment |
|---|---|---|
| PostgreSQL | `COMMENT ON` | No limit |
| SQL Server | Extended property `MS_Description` | 3,750 characters |
| MySQL, MariaDB | `COMMENT` | 1,024 characters for a column, 2,048 for a table |
| SQLite | SQLite has no comments, and DapperMatic ignores them | — |

If a comment is too long, the database refuses it.

If you change the text in your model, the migrator changes the comment in the database. If your model has no comment, DapperMatic leaves the comment in the database as it is. To remove a comment, use an empty text: `comment: ""`.

## Index Annotations

### DmIndexAttribute

Creates database indexes for performance optimization.

```csharp
// Simple index on property - Note: columnNames is required, even for single properties
[DmIndex(columnNames: new[] { "Email" }, indexName: "IX_Users_Email")]
public class User
{
    public string Email { get; set; }

    // Unique index
    public string Username { get; set; }
}

// Composite indexes on class
[DmIndex(columnNames: new[] { "LastName", "FirstName" }, indexName: "IX_Users_Name")]
[DmIndex(isUnique: true, columnNames: new[] { "Email" }, indexName: "IX_Users_Email_Unique")]
public class User
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string Email { get; set; }
}
```

#### Column Sort Direction (ASC/DESC)

You can specify sort direction for index columns by appending `ASC` or `DESC` to the column name. The default is ascending.

```csharp
// Index with mixed sort directions
[DmIndex(columnNames: new[] { "last_name", "created_at DESC" }, indexName: "IX_Users_Name_Date")]
public class User
{
    [DmColumn("last_name", length: 100)]
    public string LastName { get; set; }

    [DmColumn("created_at")]
    public DateTime CreatedAt { get; set; }
}
```

The sort direction also works with `[DmPrimaryKeyConstraint]` and `[DmUniqueConstraint]`:

```csharp
// Primary key with descending sort
[DmPrimaryKeyConstraint(new[] { "id DESC" }, "PK_Events")]
public class Event
{
    [DmColumn("id")]
    public int Id { get; set; }
}

// Unique constraint with mixed sort directions
[DmUniqueConstraint(columnNames: new[] { "tenant_id", "email DESC" }, constraintName: "UQ_Users_Tenant_Email")]
public class TenantUser
{
    [DmColumn("tenant_id")]
    public Guid TenantId { get; set; }

    [DmColumn("email", length: 320)]
    public string Email { get; set; }
}
```

#### Expressions, conditions and included columns

```csharp
[DmTable("app", "users")]
[DmIndex(
    columnNames: ["tenant_id", "(lower(email))"],
    indexName: "ix_users_email",
    IncludedColumns = ["display_name"],
    Condition = "deleted_at IS NULL")]
public class User
{
    // ...
}
```

- To use an expression as a key, put it in parentheses.
- `Condition` limits the index to the rows that meet it.
- `IncludedColumns` are stored in the index, but you cannot search by them.

Not every database supports all of these. See [what each database supports](./extension-methods/index-methods#what-each-database-supports), and what DapperMatic does if it does not.

#### Indexes for one database

Each database has an attribute for what only that database supports. It has everything that `[DmIndex]` has, and more:

| Attribute | For example |
|-----------|-------------|
| [`[DmPostgreSqlIndex]`](./extension-methods/index-methods#postgresql-indexes) | GIN, GiST and BRIN indexes, operator classes |
| [`[DmSqlServerIndex]`](./extension-methods/index-methods#sql-server-indexes) | Clustered and columnstore indexes, fill factor, compression |
| [`[DmMySqlIndex]`](./extension-methods/index-methods#mysql-and-mariadb-indexes), also for MariaDB | Full-text, spatial and vector indexes, prefix lengths |
| [`[DmSqliteIndex]`](./extension-methods/index-methods#sqlite-indexes) | Collations |


```csharp
[DmTable("app", "documents")]
[DmPostgreSqlIndex(columnNames: ["data"], indexName: "ix_documents_data",
    Method = "gin", OperatorClasses = ["jsonb_path_ops"])]
public class Document
{
    // ...
}
```

The other databases ignore this index. To have an index there too, give all of them the same name. Each database then uses the attribute that is for it. If there is none, it uses the `[DmIndex]`:

```csharp
[DmIndex(columnNames: ["title"], indexName: "ix_documents_title")]
[DmPostgreSqlIndex(columnNames: ["title"], indexName: "ix_documents_title",
    Method = "gin", OperatorClasses = ["gin_trgm_ops"])]
[DmMySqlIndex(columnNames: ["title"], indexName: "ix_documents_title",
    IndexType = DmMySqlIndexType.FullText)]
```

## Renaming with PreviousNames

To rename a table, column, index or constraint, change its name in the attribute and add the old name to `PreviousNames`. [Reconciliation](./extension-methods/reconciliation-methods#renames) and the [migrator](./migrations#renaming-tables-and-columns) then rename the existing element and keep its data. Without `PreviousNames`, they create a new, empty element.

These attributes have the property: `DmTable`, `DmColumn`, `DmIndex`, `DmUniqueConstraint`, `DmCheckConstraint` and `DmForeignKeyConstraint`.

```csharp
[DmTable("app", "customers", PreviousNames = new[] { "users" })]
public class Customer
{
    [DmColumn("id", isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("email_address", length: 320, PreviousNames = new[] { "email" })]
    [DmIndex(false, null, "ix_customers_email", PreviousNames = new[] { "ix_users_email_lookup" })]
    public string EmailAddress { get; set; } = default!;
}
```

If an element had several names, list all of them.

You do not need to list names that DapperMatic generated, such as `ix_users_email` or `ck_users_age`. Reconciliation finds those itself.

You can leave the previous names in your model after the rename. They have no effect when the current name exists.

If you build your models in code, use the same property on the model classes, such as `DmTable.PreviousNames` and `DmColumn.PreviousNames`.

## Dropping with DmDropped Attributes

Use these attributes to drop elements that a table no longer has. Put them on the class, and use the names in the database:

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

The attributes do nothing on their own. The [migrator](./migrations#dropping-columns-constraints-indexes-and-tables) drops these elements when it runs, and `ReconcileTableAsync` drops them if you set `applyDrops`.

## Attributes for One Database

Some attributes are for one database only. For example, the attributes for PostgreSQL start with `DmPostgreSql`, those for SQL Server with `DmSqlServer`, those for MySQL and MariaDB with `DmMySql`, and those for SQLite with `DmSqlite`. The other databases ignore them, so you can use the same model everywhere.

| Attribute | Purpose |
|-----------|---------|
| `[DmPostgreSqlIndex]`, `[DmSqlServerIndex]`, `[DmMySqlIndex]`, `[DmSqliteIndex]` | An [index](#indexes-for-one-database) with what only that database supports |
| `[DmPostgreSqlPolicy]` | A row-level security policy |
| `[DmPostgreSqlRowSecurity]` | Row-level security without a policy, or for the owner too |
| `[DmPostgreSqlGrant]` | Permissions for a role |
| `[DmPostgreSqlTrigger]`, `[DmSqlServerTrigger]`, `[DmMySqlTrigger]`, `[DmSqliteTrigger]` | A [trigger](./triggers) on the table |
| `[DmPostgreSqlDroppedTriggers]`, `[DmSqlServerDroppedTriggers]`, `[DmMySqlDroppedTriggers]`, `[DmSqliteDroppedTriggers]` | Triggers to drop |
| `[DmPostgreSqlFunction]`, `[DmSqlServerFunction]`, `[DmMySqlFunction]` | A [function](#functions), on a class of its own |
| `[DmPostgreSqlMaterializedView]` | A [materialized view](#materialized-views-on-postgresql), on a class of its own |
| `[DmPostgreSqlExclusionConstraint]` | An [exclusion constraint](#exclusion-constraints-on-postgresql) |
| `[DmPostgreSqlDroppedExclusionConstraints]` | Exclusion constraints to drop |
| `[DmPostgreSqlDroppedPolicies]` | Policies to drop |
| `[DmPostgreSqlEnum]` | An [enum type](#enums-on-postgresql) for a .NET enum |
| `[DmPostgreSqlDomain]` | A [domain](#domains-on-postgresql): a type with a check |
| `[DmPostgreSqlExtension]` | An [extension](#extensions-on-postgresql), such as `citext` |
| `[DmSqlServerPolicy]` | The security policy of the table |
| `[DmSqlServerGrant]` | Permissions for a role or user |
| `[DmSqlServerNonclusteredPrimaryKey]` | A [nonclustered primary key](#nonclustered-primary-keys-on-sql-server) |
| `[DmSqlServerDroppedPolicies]` | Policies to drop |
| `[DmMySqlFilteredView]` | A view that shows some of the rows, in place of a policy |
| `[DmMySqlGrant]` | Permissions for a role or user, on the table or on a view |
| `[DmMySqlDroppedFilteredViews]` | Filtered views to drop |

See [Row-Level Security](./row-level-security#policies-on-your-models) for examples of policies, permissions and views.

If you build your models in code, add an index such as `DmPostgreSqlIndex` to `DmTable.Indexes`. Add the other elements to `DmTable.ProviderElements`, such as `new DmPostgreSqlPolicy("org_member", "organization_id = app.current_org_id()")`.

### Exclusion Constraints on PostgreSQL

An exclusion constraint makes sure that no two rows match. For example, no two bookings of the same room can overlap:

```csharp
[DmPostgreSqlExclusionConstraint("ex_bookings_room", "USING gist (room_id WITH =, during WITH &&)")]
public class Booking
{
    [DmColumn("room_id")]
    public int RoomId { get; set; }

    [DmColumn("during", providerDataType: "{postgresql:tstzrange}")]
    public NpgsqlRange<DateTimeOffset> During { get; set; }
}
```

The second argument is the SQL that follows `EXCLUDE`. It uses the names of columns, and can end with `WHERE (...)` or `DEFERRABLE`. To use `=` in a `gist` constraint, add `[DmPostgreSqlExtension("btree_gist")]` too.

The migrator creates the constraint, and replaces it when the definition in your model changes. If existing rows break the constraint, PostgreSQL refuses it, and the run stops and rolls back. To compare the definitions, the migrator needs the `TEMPORARY` permission on the database, which every role has by default. Without it, the migrator only reports the difference. To rename a constraint, set `PreviousNames`. To drop one, add its name to `[DmPostgreSqlDroppedExclusionConstraints]`. When you drop a column, PostgreSQL also drops the exclusion constraints that use it.

`db.PostgreSql()` has [methods for exclusion constraints](./extension-methods/postgresql-methods#exclusion-constraints) too.

### Enums on PostgreSQL

DapperMatic stores a .NET enum as a number. On PostgreSQL, you can store it as an enum type instead. Then you see names in the database, and PostgreSQL refuses other values:

```csharp
[DmPostgreSqlEnum("order_status")]
public enum OrderStatus
{
    Pending,
    Shipped,
}

public class Order
{
    [DmColumn("status", defaultExpression: "'Pending'")]
    public OrderStatus Status { get; set; }
}
```

The attribute is on the enum, so every column with that enum gets the type. The values have the names of the members, in the order of their numbers. The other databases ignore the attribute and store the number, so there you need another default.

Dapper sends an enum as a number. DapperMatic therefore creates casts from numbers and from text, which PostgreSQL uses when you write to a column. In a condition, add the cast yourself:

```csharp
await db.ExecuteAsync("INSERT INTO orders (status) VALUES (@Status)", order);
await db.QueryAsync<Order>("SELECT * FROM orders WHERE status = @status::order_status", new { status = OrderStatus.Shipped });
```

A number that the enum does not have gives an error.

| Property | Purpose |
|----------|---------|
| `SchemaName` | The schema of the type. By default, each schema with such a table has its own type. |
| `HasCasts` | Set it to `false` if you do not want the casts. Your SQL must then convert every value. |
| `PreviousNames` | Earlier names of the type |

The migrator follows the changes in your enum:

| You | The migrator |
|-----|--------------|
| Add a member | Adds the value. |
| Rename a member | Renames the value, if you put `[DmPostgreSqlEnumValue(PreviousNames = ["Sent"])]` on the member. Without the attribute, it adds a value and reports the old one. |
| Remove a member | Reports the value. PostgreSQL cannot remove one. |
| Change the number of a member | Changes the cast. The rows keep their values. |
| Set `HasCasts` to `false` | Drops the casts. |
| Change the order | Reports it. PostgreSQL cannot change the order. |
| Add the attribute to an enum that you store as a number | Creates the type, and reports the column. |

To convert a column with numbers, drop its default, and change the type. PostgreSQL locks the table while it does this:

```csharp
await db.AlterColumnIfExistsAsync<Order>(o => o.Status);
```

You cannot use the attribute on an enum with `[Flags]`, or on one with the same number twice. The numbers of the enum cannot be `sbyte`, `ushort`, `uint` or `ulong`, which PostgreSQL does not have. A collection of enum values, such as `OrderStatus[]`, does not use the type.

::: warning Row-level security
PostgreSQL does not use an index on an enum or `citext` column for a user that a policy applies to. If you search a large table with row-level security by such a column, store the enum as a number.
:::

### Domains on PostgreSQL

A domain is a type with a check. Several columns can share it:

```csharp
[DmPostgreSqlDomain("email", "text", Check = "VALUE LIKE '%@%'")]
public class Customer
{
    [DmColumn("email", providerDataType: "{postgresql:email}")]
    public string Email { get; set; }
}
```

In the check, `VALUE` is the value of the column. You can also set `DefaultExpression`, `IsNullable`, `Collation`, `SchemaName` and `PreviousNames`. If several classes use the domain, declare it in the same way on each. A domain can be based on another domain or on an enum type.

The migrator changes the check, the default and `NOT NULL` when they change in your model. If rows break the new check, the domain stays as it is, and the table is `Pending`. PostgreSQL cannot change the type or the collation of a domain, so the migrator reports that.

### Extensions on PostgreSQL

Declare an extension on a class that needs it:

```csharp
[DmPostgreSqlExtension("citext")]
public class Customer
{
    [DmColumn("name", providerDataType: "{postgresql:citext}")]
    public string Name { get; set; }
}
```

The migrator creates the extension, and the extensions that it needs. The server must have its files, and the user must have permission to create it. Set `SchemaName` to put its types and functions in another schema than the default one. Set `Version` to have the migrator update it to that version.

DapperMatic never drops an enum type, a domain or an extension that you remove from your models. Use the [methods for PostgreSQL](./extension-methods/postgresql-methods#enums-domains-and-extensions) for that.

### Nonclustered Primary Keys on SQL Server

SQL Server stores the rows of a table in the order of its primary key. To store them without an order, make the key nonclustered:

```csharp
[DmSqlServerNonclusteredPrimaryKey]
public class ImportedRow
{
    [DmColumn("id", isPrimaryKey: true)]
    public Guid Id { get; set; }
}
```

To store the rows in another order, add a [clustered index](#indexes-for-one-database) instead. The primary key is then nonclustered without this attribute.

DapperMatic uses the attribute only when it creates the table. If the key of an existing table differs, DapperMatic reports it as drift and does not change it.

## Complete Example

Here's a comprehensive example showing multiple annotations on a single class:

```csharp
[DmTable("dbo", "Orders")]
[DmIndex(columnNames: new[] { "UserId", "OrderDate" }, indexName: "IX_Orders_User_Date")]
[DmCheckConstraint("TotalAmount > 0", "CK_Orders_TotalAmount_Positive")]
[DmForeignKeyConstraint(
    sourceColumnNames: new[] { "UserId" },
    referencedType: typeof(User),
    referencedColumnNames: new[] { "Id" },
    constraintName: "FK_Orders_Users",
    onDelete: DmForeignKeyAction.Restrict)]
public class Order
{
    [DmColumn("order_id", isAutoIncrement: true, isPrimaryKey: true)]
    public int Id { get; set; }

    [DmColumn("user_id", isIndexed: true)]
    public int UserId { get; set; }

    [DmColumn("order_number", length: 50)]
    [DmUniqueConstraint(constraintName: "UQ_Orders_OrderNumber")]
    public string OrderNumber { get; set; }

    [DmColumn("order_date", isIndexed: true)]
    [DmDefaultConstraint("GETDATE()", "DF_Orders_OrderDate")]
    public DateTime OrderDate { get; set; }

    [DmColumn("total_amount", precision: 10, scale: 2)]
    public decimal TotalAmount { get; set; }

    [DmColumn("status", length: 20)]
    [DmDefaultConstraint("'Pending'", "DF_Orders_Status")]
    [DmCheckConstraint("Status IN ('Pending', 'Processing', 'Shipped', 'Delivered', 'Cancelled')",
                       "CK_Orders_Status_Valid")]
    public string Status { get; set; }

    [DmColumn("notes", length: 1000, isNullable: true)]
    public string? Notes { get; set; }

    // Navigation properties ignored
    [DmIgnore]
    public User User { get; set; }

    [DmIgnore]
    public List<OrderItem> Items { get; set; } = new();
}

// Usage
DmTable orderTable = DmTableFactory.GetTable(typeof(Order));
await connection.CreateTableIfNotExistsAsync(orderTable);
```

## Important: Column Names in Attributes Must Match Database Column Names

::: warning
When specifying column names in class-level attributes like `[DmIndex]`, `[DmPrimaryKeyConstraint]`, and `[DmUniqueConstraint]`, you **must use the actual database column name**, not the C# property name. This means **`nameof()` will not work** if your column name differs from the property name.
:::

```csharp
// ❌ WRONG - nameof(IsActive) returns "IsActive", but the database column is "is_active"
[DmIndex(columnNames: new[] { nameof(IsActive) })]
public class User
{
    [DmColumn("is_active")]
    public bool IsActive { get; set; }
}

// ✅ CORRECT - use the database column name as specified in [DmColumn]
[DmIndex(columnNames: new[] { "is_active" })]
public class User
{
    [DmColumn("is_active")]
    public bool IsActive { get; set; }
}

// ✅ ALSO CORRECT - nameof() works when the property name matches the column name
[DmPrimaryKeyConstraint(new[] { nameof(Id) })]
public class Product
{
    [DmColumn("Id")]  // column name matches property name
    public int Id { get; set; }
}
```

This applies to all class-level attributes that accept `columnNames`: `[DmIndex]`, `[DmPrimaryKeyConstraint]`, `[DmUniqueConstraint]`, `[DmCheckConstraint]`, `[DmDefaultConstraint]`, and `[DmForeignKeyConstraint]`.

Only some characters are allowed in a name. See [Names](/guide/models#names).

## Best Practices

1. **Use meaningful constraint names** - Include table name and purpose
2. **Specify nullability explicitly** - Don't rely on defaults
3. **Group related annotations** - Put class-level constraints together
4. **Use type references** - Prefer `typeof(User)` over string table names for foreign keys
5. **Document complex expressions** - Add comments for complex check constraints
6. **Consider provider differences** - Use provider-specific types when needed
7. **Validate at compile time** - Attributes provide compile-time validation
8. **Use consistent naming** - Follow consistent patterns for constraint names
9. **Use database column names in class-level attributes** - Don't use `nameof()` if your `[DmColumn]` renames the column

## Migration from Models

You can gradually migrate from manual `DmTable` creation to data annotations:

```csharp
// Before: Manual model creation
var table = new DmTable(null /* or schemaName */, "Users")
{
    Columns = new List<DmColumn> { /* ... */ },
    PrimaryKeyConstraint = new DmPrimaryKeyConstraint("PK_Users", new[] { new DmOrderedColumn("Id") })
};

// After: Data annotations + factory
[DmTable("dbo", "Users")]
public class User
{
    [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
    public int Id { get; set; }
}

DmTable table = DmTableFactory.GetTable(typeof(User));
```

Data annotations provide a powerful, type-safe way to define your database schema directly in your C# code, making your applications more maintainable and reducing the gap between your domain models and database structure.