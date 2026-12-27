# DML Query Support

DapperMatic enhances Dapper's query capabilities by providing seamless attribute-based column mapping for DML (Data Manipulation Language) operations. This means your `QueryAsync` and `ExecuteAsync` operations work naturally with the same attributes used for DDL schema management.

## Overview

While DapperMatic's primary focus is DDL (schema management), it also provides **DML query compatibility** through global type mapping initialization. This allows you to use Dapper's query methods (`QueryAsync`, `ExecuteAsync`, etc.) with classes annotated using DapperMatic, EF Core, or ServiceStack.OrmLite attributes.

::: tip Key Benefits
- **Seamless Integration**: Initialize once, use everywhere with Dapper queries
- **Attribute Flexibility**: Supports DapperMatic, EF Core, and ServiceStack.OrmLite attributes
- **Zero Configuration**: Works automatically after initialization
- **Modern C# Support**: Full support for records with parameterized constructors
- **Performance**: No reflection overhead at query time (mapping cached)
:::

## Quick Start

### 1. Initialize Type Mapping

Call `DapperMaticTypeMapping.Initialize()` once during application startup:

```csharp
using MJCZone.DapperMatic.TypeMapping;

// In Program.cs or Startup.cs
DapperMaticTypeMapping.Initialize();

// That's it! Now Dapper queries work with mapped attributes
```

###2. Use Dapper Queries with Mapped Classes

```csharp
using MJCZone.DapperMatic.DataAnnotations;
using Dapper;

// Class with database column mapping
public class User
{
    [DmColumn("user_id")]
    public int UserId { get; set; }

    [DmColumn("first_name")]
    public string FirstName { get; set; } = string.Empty;

    [DmColumn("last_name")]
    public string LastName { get; set; } = string.Empty;

    [DmColumn("email_address")]
    public string EmailAddress { get; set; } = string.Empty;

    [DmIgnore] // Not mapped from database
    public string FullName => $"{FirstName} {LastName}";
}

// Query works automatically - column names mapped via attributes
var users = await connection.QueryAsync<User>(
    "SELECT user_id, first_name, last_name, email_address FROM users WHERE user_id = @id",
    new { id = 123 }
);
```

## Supported Attributes

DapperMatic supports attributes from three frameworks for column name mapping and property exclusion:

### DapperMatic Attributes

```csharp
using MJCZone.DapperMatic.DataAnnotations;

public class Product
{
    [DmColumn("product_id")]
    public int ProductId { get; set; }

    [DmColumn("product_name")]
    public string Name { get; set; } = string.Empty;

    [DmIgnore] // Excluded from mapping
    public decimal CalculatedTotal { get; set; }
}
```

### EF Core Attributes

```csharp
using System.ComponentModel.DataAnnotations.Schema;

public class Customer
{
    [Column("customer_id")]
    public int CustomerId { get; set; }

    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [NotMapped] // Excluded from mapping
    public string DisplayName { get; set; } = string.Empty;
}
```

### ServiceStack.OrmLite Attributes

```csharp
using ServiceStack.DataAnnotations;

public class Order
{
    [Alias("order_id")]
    public int OrderId { get; set; }

    [Alias("order_date")]
    public DateTime OrderDate { get; set; }

    [Ignore] // Excluded from mapping
    public string StatusText { get; set; } = string.Empty;
}
```

::: info Attribute Priority
When multiple mapping attributes are present, DapperMatic uses the first one found in this order:
1. `DmColumn` / `DmIgnore`
2. EF Core `Column` / `NotMapped`
3. ServiceStack.OrmLite `Alias` / `Ignore`
:::

## Modern C# Support

### Records with Parameterized Constructors

DapperMatic fully supports modern C# records:

```csharp
// Simple record with positional parameters
public record Product(int Id, string Name, decimal Price);

// Query works automatically
var products = await connection.QueryAsync<Product>(
    "SELECT id, name, price FROM products"
);
```

### Records with Column Mapping

```csharp
using MJCZone.DapperMatic.DataAnnotations;

public record OrderItem(
    [property: DmColumn("item_id")] int ItemId,
    [property: DmColumn("order_id")] int OrderId,
    [property: DmColumn("product_name")] string ProductName,
    [property: DmColumn("unit_price")] decimal UnitPrice,
    [property: DmColumn("quantity")] int Quantity
);

// Maps database columns to record properties
var items = await connection.QueryAsync<OrderItem>(
    "SELECT item_id, order_id, product_name, unit_price, quantity FROM order_items WHERE order_id = @orderId",
    new { orderId = 456 }
);
```

## Configuration Options

### Basic Initialization

```csharp
// Use default settings
DapperMaticTypeMapping.Initialize();
```

### Custom Configuration

```csharp
using MJCZone.DapperMatic.TypeMapping;

DapperMaticTypeMapping.Initialize(new DapperMaticMappingOptions
{
    // Control how type handlers are registered
    HandlerPrecedence = TypeHandlerPrecedence.OverrideExisting,

    // Enable/disable record constructor support
    EnableRecordSupport = true,

    // Store collections of simple values (string[], List<int>, ...) as JSON; see "Collections and IN lists"
    StoreSimpleCollectionsAsJson = false,

    // How values stored as JSON are serialized (default: System.Text.Json's defaults)
    JsonSerializerOptions = null,

    // Look through the application's assemblies for model property types that need a handler
    ScanEntryAssembly = true,

    // Send DateTime to SQL Server as datetime2; see "Dates on SQL Server". Null decides by the drivers present
    SendDateTimeAsDateTime2 = null,
});
```

### Handler Precedence Options

These decide what happens when a Dapper type handler is already registered for a type DapperMatic handles, typically one the application registered itself before calling `Initialize`:

- **`SkipIfExists`** (default): Keep the existing handler
- **`OverrideExisting`**: Replace it with DapperMatic's
- **`ThrowIfExists`**: Throw an `InvalidOperationException`

### Record Support

Enable or disable support for records with parameterized constructors:

```csharp
new DapperMaticMappingOptions
{
    EnableRecordSupport = true // default: true
}
```

When enabled, Dapper will map query results to record constructors. When disabled, only parameterless constructors are used.

## Type Mapping Behavior

### Enum Storage

Enums are stored as their underlying integer type (byte, short, int, or long). This aligns with Dapper's default enum handling:

```csharp
public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    Shipped = 2,
    Delivered = 3
}

public class Order
{
    public int OrderId { get; set; }
    public OrderStatus Status { get; set; } // Stored as INT
}

// Queries work naturally - Dapper handles enum conversion
var orders = await connection.QueryAsync<Order>(
    "SELECT order_id, status FROM orders WHERE status = @status",
    new { status = OrderStatus.Shipped } // Passed as integer (2)
);
```

### Property Name Fallback

If no mapping attribute is found, DapperMatic falls back to case-insensitive property name matching:

```csharp
public class SimpleUser
{
    // Maps to "Id" or "id" or "ID" column
    public int Id { get; set; }

    // Maps to "Name" or "name" or "NAME" column
    public string Name { get; set; } = string.Empty;
}
```

Anything else maps the way Dapper maps it: a snake_case column such as `first_name` maps to `FirstName` when `Dapper.DefaultTypeMap.MatchNamesWithUnderscores` is on, public fields map like properties, and `[ExplicitConstructor]` is honoured.

## What Maps Out of the Box

After `Initialize()`, every type below can be written as a parameter and read back into a property, on every provider, with nothing registered. The column types are the ones DapperMatic creates for a property of that type.

| .NET type | Stored as |
|-----------|-----------|
| `bool`, `byte`, `short`, `int`, `long`, `float`, `double`, `decimal`, `char`, `string` | The provider's own type |
| `sbyte`, `ushort`, `uint`, `ulong` | Unsigned types on MySQL and MariaDB; elsewhere the next larger signed type, and `decimal(20,0)` / `numeric(20,0)` for `ulong` |
| `Half` | `real` (MySQL `float`) |
| `Int128`, `UInt128`, `BigInteger` | Their digits as text: every driver reads decimal columns into `System.Decimal`, which overflows past 28 digits |
| `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan` | The provider's own type, or text on SQLite |
| Enums | Their underlying integer type |
| Nullable forms of all of these | The same, allowing nulls |
| `byte[]` | Binary |
| `Uri`, `Version`, `IPEndPoint`, `char[]` | Text |
| `IPAddress`, `IPNetwork`, `PhysicalAddress` | `inet`, `cidr`, `macaddr` on PostgreSQL; text elsewhere |
| `XDocument`, `XElement` | `xml` on SQL Server and PostgreSQL; text elsewhere |
| `JsonDocument`, `JsonElement`, `JsonNode`, `JsonObject`, `JsonArray`, `JsonValue` | JSON: `jsonb` on PostgreSQL, `json` on MySQL, text elsewhere |
| Dictionaries, of any key and value types | JSON |
| Collections of objects: `List<OrderLine>`, `OrderLine[]`, `IReadOnlyList<Address>`, `HashSet<Tag>`, ... | JSON |
| Collections of simple values: `string[]`, `List<int>`, `HashSet<Guid>`, ... | See [Collections and IN lists](#collections-and-in-lists) |
| Objects of your own types | JSON, where the property is a column; see [Your own types](#your-own-types) |

### Collections and IN Lists

Dapper uses one handler per .NET type for every parameter, and a type with a handler is no longer expanded into a list for `WHERE id IN @ids`. So a collection of simple values (numbers, strings, Guids, dates and times, or enums, in an array, list, set or any other collection) keeps Dapper's own behaviour by default:

- `WHERE id IN @ids` expands on every provider. On PostgreSQL, Dapper passes the collection as one array, which takes `WHERE id = ANY(@ids)`.
- PostgreSQL stores arrays natively: `int[]` in an `integer[]` column, `string[]` in `text[]`, and so on.
- On SQL Server, MySQL and SQLite, such a collection cannot be written to a column.

To store them as JSON columns instead, at the cost of `IN` lists of those types:

```csharp
// Every collection of simple values
DapperMaticTypeMapping.Initialize(new DapperMaticMappingOptions { StoreSimpleCollectionsAsJson = true });

// Or only the types you store, after Initialize()
DapperMaticTypeMapping.RegisterJsonTypes(typeof(List<string>), typeof(int[]));
```

Arrays registered this way stay native on PostgreSQL. `DateTimeOffset[]` is the one exception to the default: it always has a handler, because Npgsql reads `timestamptz[]` as `DateTime[]`.

Collections of anything else, and dictionaries, are never used for `IN` lists, so they are always JSON.

### Dates on SQL Server

DapperMatic creates `DateTime` columns as `datetime2`. Dapper on its own sends a `DateTime` as `datetime`, which rounds the time to about 3 milliseconds and refuses years before 1753, so a value read from a `datetime2` column and sent back in `WHERE updated_at = @updatedAt` finds nothing. `Initialize()` makes Dapper send `datetime2`, depending on the drivers the application has:

| Drivers in the application | Dates sent to SQL Server |
|----------------------------|--------------------------|
| SQL Server, with or without MySqlConnector and Microsoft.Data.Sqlite | `datetime2` everywhere |
| Also Npgsql or System.Data.SQLite | `datetime2`, except in `IN` lists |
| Also MySql.Data | As Dapper sends them, unless `SendDateTimeAsDateTime2 = true` |

Those three drivers do not accept `datetime2` for every date, so beside them a type handler is used, and Dapper does not call handlers for the values of an `IN` list. On SQL Server such a list does not match `datetime2` columns, and does not use an index on `datetime` columns. With MySql.Data a handler makes every `IN` list of dates find nothing, so it is registered there only on request. Dates sent to the other databases DapperMatic supports are stored and compared as before.

Two kinds of application need to look further:

- **A driver for another database**, such as Oracle or an ODBC driver, gets `datetime2` as well in the first case of the table. Set `SendDateTimeAsDateTime2 = false` if it does not accept that.
- **Your own Dapper handler for `DateTime`** keeps reading dates. In the first case of the table they are sent as `datetime2` all the same, unless you removed Dapper's type map so that your handler writes them. In that case, and in the second case of the table, your handler takes the place of DapperMatic's, so set `parameter.DbType = DbType.DateTime2` in it and remove Dapper's type map with `SqlMapper.RemoveTypeMap(typeof(DateTime))`.

#### Columns that are still `datetime`

Version 0.2.0 and earlier created `datetime` columns, and neither the migrator nor reconciliation changes them. They have the opposite problem: most values read from one no longer equal it when sent as `datetime2`. New columns are `datetime2`, so an upgraded database has both kinds, and no single setting suits both. If your queries compare dates for equality, choose one kind:

- **Convert the old columns** to `datetime2`. SQL Server refuses this while an index or a default constraint uses the column, so drop those first.

  ```csharp
  await connection.AlterColumnIfExistsAsync(null, "orders", "updated_at", "datetime2", isNullable: false);
  ```

- **Or stay with `datetime`**: set `SendDateTimeAsDateTime2 = false`, and give the date properties of your models `providerDataType: "{sqlserver:datetime}"`, so that new columns match the old ones.

### Decimals on SQLite with .NET 11

SQLite stores a decimal with a fraction as a floating-point number. Up to .NET 10, converting one back to a `decimal` rounded it to 15 digits; .NET 11 returns its exact binary value, so a stored `12.34` is read as `12.339999999999999857891452848`. This happens with Dapper alone too.

- **Microsoft.Data.Sqlite**: call `DapperMaticTypeMapping.Initialize()`, and decimals are read with the digits that were stored.
- **System.Data.SQLite**: the driver converts the value before Dapper sees it, so add `Flags=Default,GetDecimalAsText` to the connection string.

### Unions

On .NET 11, a C# union in a model is stored as JSON like any other type of your own. The JSON holds the value without saying which case it is, so a union with more than one object case needs `[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]`, which tells the cases apart by their properties. Without it such a value is written, but reading it fails.

### Your Own Types

Dapper needs a handler registered for each exact type, so DapperMatic registers them from your models: those it finds in your application's assemblies when `Initialize()` runs (unless `ScanEntryAssembly` is off), those `DmTableFactory` builds, and any Dapper reads. Then:

- A collection or dictionary property is stored as JSON, whatever it holds: `List<OrderLine>`, `Dictionary<string, Address>`.
- An object property is stored as JSON only where it is clearly a column: it has a `[DmColumn]` or `[Column]` attribute, or its class has `[DmTable]` or `[Table]`. A handler for a type stops Dapper reading that type as rows, so a navigation property such as `Order.Customer`, filled by multi-mapping, is left alone, and so is any type with `[DmTable]` or `[Table]` of its own.

```csharp
public class Order
{
    public int Id { get; set; }

    // JSON: a collection
    public List<OrderLine> Lines { get; set; } = [];

    // JSON: a column
    [DmColumn("shipping_address")]
    public Address? ShippingAddress { get; set; }

    // Not stored: filled by multi-mapping
    public Customer? Customer { get; set; }
}
```

Dapper never asks before writing a parameter, so a model written before it is ever read must already be known. If one lives somewhere the scan does not reach, such as an assembly loaded later, register it:

```csharp
DapperMaticTypeMapping.RegisterModels(typeof(Order), typeof(Invoice));
DapperMaticTypeMapping.RegisterAssembly(typeof(Order).Assembly);
DapperMaticTypeMapping.RegisterJsonTypes(typeof(Address)); // a type stored as JSON wherever it appears
```

## Advanced Type Support

DapperMatic provides type handlers for complex data types, enabling seamless serialization and deserialization across all database providers.

### XML Support

Store and query XML data using `XDocument`:

```csharp
using System.Xml.Linq;

public class Document
{
    [DmColumn("document_id")]
    public int DocumentId { get; set; }

    [DmColumn("title")]
    public string Title { get; set; } = string.Empty;

    [DmColumn("metadata")]
    public XDocument? Metadata { get; set; } // Stored as XML/TEXT
}

// Insert with XML data
var doc = new Document
{
    Title = "Product Catalog",
    Metadata = new XDocument(
        new XElement("metadata",
            new XElement("version", "1.0"),
            new XElement("author", "John Doe"),
            new XElement("tags",
                new XElement("tag", "electronics"),
                new XElement("tag", "gadgets")
            )
        )
    )
};

await connection.ExecuteAsync(
    "INSERT INTO documents (title, metadata) VALUES (@title, @metadata)",
    new { title = doc.Title, metadata = doc.Metadata }
);

// Query with XML data
var documents = await connection.QueryAsync<Document>(
    "SELECT document_id, title, metadata FROM documents"
);

// Access XML data
foreach (var document in documents)
{
    var version = document.Metadata?.Root?.Element("version")?.Value;
    Console.WriteLine($"{document.Title} - Version: {version}");
}
```

::: tip Cross-Database Support
XML type handlers work across **all database providers** (SQL Server, MySQL, MariaDB, PostgreSQL, SQLite). PostgreSQL automatically uses the native `xml` type for optimal performance.
:::

### JSON Support

Store and query JSON data using `JsonDocument`:

```csharp
using System.Text.Json;

public class Product
{
    [DmColumn("product_id")]
    public int ProductId { get; set; }

    [DmColumn("product_name")]
    public string ProductName { get; set; } = string.Empty;

    [DmColumn("specifications")]
    public JsonDocument? Specifications { get; set; } // Stored as JSON
}

// Insert with JSON data
var product = new Product
{
    ProductName = "Laptop",
    Specifications = JsonDocument.Parse(@"{
        ""brand"": ""TechCorp"",
        ""model"": ""Pro 15"",
        ""cpu"": ""Intel i7"",
        ""ram"": ""16GB"",
        ""storage"": ""512GB SSD""
    }")
};

await connection.ExecuteAsync(
    "INSERT INTO products (product_name, specifications) VALUES (@name, @specs)",
    new { name = product.ProductName, specs = product.Specifications }
);

// Query with JSON data
var products = await connection.QueryAsync<Product>(
    "SELECT product_id, product_name, specifications FROM products"
);

// Access JSON data
foreach (var prod in products)
{
    var brand = prod.Specifications?.RootElement.GetProperty("brand").GetString();
    var model = prod.Specifications?.RootElement.GetProperty("model").GetString();
    Console.WriteLine($"{prod.ProductName}: {brand} {model}");
}
```

::: tip PostgreSQL Optimization
On PostgreSQL, JSON type handlers automatically use the native `jsonb` type for better query performance and indexing capabilities. Other databases store JSON as text.
:::

### Dictionary Support

Store and query key-value pairs using `Dictionary<TKey, TValue>`:

```csharp
public class UserSettings
{
    [DmColumn("user_id")]
    public int UserId { get; set; }

    [DmColumn("username")]
    public string Username { get; set; } = string.Empty;

    [DmColumn("preferences")]
    public Dictionary<string, string>? Preferences { get; set; } // Stored as JSON, jsonb on PostgreSQL
}

// Insert with dictionary
var settings = new UserSettings
{
    UserId = 1,
    Username = "jdoe",
    Preferences = new Dictionary<string, string>
    {
        ["theme"] = "dark",
        ["language"] = "en-US",
        ["timezone"] = "America/New_York",
        ["notifications"] = "enabled"
    }
};

await connection.ExecuteAsync(
    "INSERT INTO user_settings (user_id, username, preferences) VALUES (@userId, @username, @prefs)",
    new { userId = settings.UserId, username = settings.Username, prefs = settings.Preferences }
);

// Query with dictionary
var userSettings = await connection.QueryAsync<UserSettings>(
    "SELECT user_id, username, preferences FROM user_settings WHERE user_id = @userId",
    new { userId = 1 }
);

// Access dictionary data
foreach (var setting in userSettings)
{
    Console.WriteLine($"User: {setting.Username}");
    if (setting.Preferences != null)
    {
        foreach (var (key, value) in setting.Preferences)
        {
            Console.WriteLine($"  {key}: {value}");
        }
    }
}
```

### List Support

Store and query collections using `List<T>`. A list of objects is stored as JSON as it is; a list of simple values, such as the `List<string>` here, needs `StoreSimpleCollectionsAsJson` or `RegisterJsonTypes(typeof(List<string>))` first, because by default it is left to Dapper for `IN` lists. See [Collections and IN lists](#collections-and-in-lists).

```csharp
public class BlogPost
{
    [DmColumn("post_id")]
    public int PostId { get; set; }

    [DmColumn("title")]
    public string Title { get; set; } = string.Empty;

    [DmColumn("tags")]
    public List<string>? Tags { get; set; } // Stored as JSON array
}

// Insert with list
var post = new BlogPost
{
    Title = "Getting Started with DapperMatic",
    Tags = new List<string> { "dapper", "orm", "database", "tutorial" }
};

await connection.ExecuteAsync(
    "INSERT INTO blog_posts (title, tags) VALUES (@title, @tags)",
    new { title = post.Title, tags = post.Tags }
);

// Query with list
var posts = await connection.QueryAsync<BlogPost>(
    "SELECT post_id, title, tags FROM blog_posts"
);

// Access list data
foreach (var blogPost in posts)
{
    Console.WriteLine($"{blogPost.Title}");
    Console.WriteLine($"  Tags: {string.Join(", ", blogPost.Tags ?? new List<string>())}");
}
```

::: info Supported Collection Types
Any collection or dictionary is stored as JSON: `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `HashSet<T>`, `ImmutableArray<T>`, `Dictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>` and the rest, of your own types as much as of the framework's. The one exception is a collection of simple values; see [Collections and IN lists](#collections-and-in-lists).
:::

### Performance Characteristics

| Type | Storage Method | Performance | Cross-Database |
|------|---------------|-------------|----------------|
| `XDocument` | XML/TEXT serialization | ~1-5ms | ✅ All providers |
| `JsonDocument` | JSON serialization | ~1-5ms | ✅ All providers |
| `Dictionary<TKey, TValue>` | JSON serialization | ~1-5ms | ✅ All providers |
| `List<T>` | JSON array serialization | ~1-5ms | ✅ All providers |
| Arrays (`T[]`) | PostgreSQL: Native arrays<br/>Others: JSON | PostgreSQL: **~0.1ms**<br/>Others: ~1-5ms | ✅ All providers |
| `DateOnly` | PostgreSQL: Native date<br/>SQL Server: DateTime<br/>SQLite: String | ~0.1-1ms | ✅ All providers |
| `TimeOnly` | PostgreSQL: Native time<br/>SQL Server: TimeSpan<br/>SQLite: String | ~0.1-1ms | ✅ All providers |
| `DateTimeOffset` | PostgreSQL: Native timestamptz<br/>SQL Server: Native<br/>SQLite: String | ~0.1-1ms | ✅ All providers |
| `IPAddress` | PostgreSQL: Native inet<br/>Others: String | PostgreSQL: **~0.1ms**<br/>Others: ~1-2ms | ✅ All providers |
| `PhysicalAddress` | PostgreSQL: Native macaddr<br/>Others: String | PostgreSQL: **~0.1ms**<br/>Others: ~1-2ms | ✅ All providers |
| `IPNetwork` | PostgreSQL: Native cidr<br/>Others: String | PostgreSQL: **~0.1ms**<br/>Others: ~1-2ms | ✅ All providers |
| `NpgsqlCidr` (obsolete from Npgsql 10) | PostgreSQL: Native cidr<br/>Others: String | PostgreSQL: **~0.1ms**<br/>Others: ~1-2ms | ✅ All providers |
| `NpgsqlRange<T>` | PostgreSQL: Native ranges<br/>Others: JSON | PostgreSQL: **~0.1ms**<br/>Others: ~1-5ms | ✅ All providers |

::: tip PostgreSQL Performance
PostgreSQL automatically benefits from native types for optimal performance:
- **Native types** (`xml`, `jsonb`, `inet`, `macaddr`, `cidr`, range types): Fast, indexable, with specialized operators
- **JSON serialization** (other providers): Reliable cross-database compatibility
- **String serialization** (network types on non-PostgreSQL): Simple and portable
:::

### Scalar DateTime Types

DapperMatic provides smart type handlers for `DateOnly`, `TimeOnly`, and `DateTimeOffset` scalar values with automatic provider-specific handling, on Npgsql 9 and 10:

```csharp
public class Event
{
    [DmColumn("event_id")]
    public int EventId { get; set; }

    [DmColumn("event_name")]
    public string EventName { get; set; } = string.Empty;

    [DmColumn("event_date")]
    public DateOnly? EventDate { get; set; } // Smart handler for all providers

    [DmColumn("start_time")]
    public TimeOnly? StartTime { get; set; } // Smart handler for all providers

    [DmColumn("created_at")]
    public DateTimeOffset? CreatedAt { get; set; } // Smart handler for all providers
}

// Insert with scalar temporal values
var evt = new Event
{
    EventName = "Conference",
    EventDate = new DateOnly(2025, 6, 15),
    StartTime = new TimeOnly(9, 0, 0),
    CreatedAt = DateTimeOffset.UtcNow
};

await connection.ExecuteAsync(
    "INSERT INTO events (event_name, event_date, start_time, created_at) VALUES (@name, @date, @time, @created)",
    new { name = evt.EventName, date = evt.EventDate, time = evt.StartTime, created = evt.CreatedAt }
);

// Query with scalar temporal values
var events = await connection.QueryAsync<Event>(
    "SELECT event_id, event_name, event_date, start_time, created_at FROM events"
);
```

::: tip Provider-Specific Behavior
The smart scalar DateTime type handler automatically adapts to each provider:
- **PostgreSQL**: Sets `DbType` explicitly for Npgsql 9.x compatibility; handles `DateTime` → `DateOnly` and `TimeSpan` → `TimeOnly` conversions
- **SQL Server**: Converts `DateOnly` to `DateTime` and `TimeOnly` to `TimeSpan` for SqlClient compatibility
- **MySQL**: Sets `DbType` and passes values directly
- **SQLite**: Converts to/from string format (`yyyy-MM-dd`, `HH:mm:ss.fffffff`, etc.)
:::

**Supported Scalar Temporal Types** (3 total):
- `DateOnly` / `DateOnly?` - Calendar dates
- `TimeOnly` / `TimeOnly?` - Time of day
- `DateTimeOffset` / `DateTimeOffset?` - Date/time with timezone offset

### Array Support

Store and query arrays with automatic provider optimization. PostgreSQL stores arrays of simple values natively by default; on the other providers they are JSON only with `StoreSimpleCollectionsAsJson` or `RegisterJsonTypes`, as described in [Collections and IN lists](#collections-and-in-lists). Arrays of objects are JSON everywhere.

```csharp
public class Product
{
    [DmColumn("product_id")]
    public int ProductId { get; set; }

    [DmColumn("product_name")]
    public string ProductName { get; set; } = string.Empty;

    [DmColumn("tags")]
    public string[]? Tags { get; set; } // Smart array handler

    [DmColumn("related_ids")]
    public int[]? RelatedIds { get; set; } // Smart array handler
}

// Insert with arrays
var product = new Product
{
    ProductName = "Laptop",
    Tags = new[] { "electronics", "computers", "portable" },
    RelatedIds = new[] { 101, 102, 105 }
};

await connection.ExecuteAsync(
    "INSERT INTO products (product_name, tags, related_ids) VALUES (@name, @tags, @ids)",
    new { name = product.ProductName, tags = product.Tags, ids = product.RelatedIds }
);

// Query with arrays
var products = await connection.QueryAsync<Product>(
    "SELECT product_id, product_name, tags, related_ids FROM products"
);

// Access array data
foreach (var prod in products)
{
    Console.WriteLine($"{prod.ProductName}:");
    Console.WriteLine($"  Tags: {string.Join(", ", prod.Tags ?? Array.Empty<string>())}");
    Console.WriteLine($"  Related: {string.Join(", ", prod.RelatedIds ?? Array.Empty<int>())}");
}
```

::: tip Smart Array Performance
DapperMatic uses **runtime provider detection** for optimal performance:
- **PostgreSQL**: Native arrays (text[], int4[], etc.) - **10-50x faster** than JSON!
- **Other providers**: JSON array serialization, when asked for
:::

**Native Array Types on PostgreSQL** (14 total):
- **Primitives**: `string[]`, `int[]`, `long[]`, `short[]`, `bool[]`
- **Decimals**: `double[]`, `float[]`, `decimal[]`
- **Temporal**: `Guid[]`, `DateTime[]`, `DateTimeOffset[]`, `DateOnly[]`, `TimeOnly[]`, `TimeSpan[]`

`byte[]` is not an array of values here: it is binary data, stored natively by every provider.

### Network Types Support

Store and query network addresses using standard .NET types:

```csharp
using System.Net;
using System.Net.NetworkInformation;

// Approach 1: Using typed properties (recommended for DDL)
public class NetworkDevice
{
    [DmColumn("device_id")]
    public int DeviceId { get; set; }

    [DmColumn("device_name")]
    public string DeviceName { get; set; } = string.Empty;

    [DmColumn("ip_address")]
    public IPAddress? IPAddress { get; set; } // PostgreSQL: inet, Others: string

    [DmColumn("mac_address")]
    public PhysicalAddress? MacAddress { get; set; } // PostgreSQL: macaddr, Others: string

    [DmColumn("subnet")]
    public IPNetwork? Subnet { get; set; } // PostgreSQL: cidr, Others: string
}

// Approach 2: Using object with providerDataType (for DDL with object types)
public class NetworkDeviceAlt
{
    [DmColumn("device_id")]
    public int DeviceId { get; set; }

    [DmColumn("device_name")]
    public string DeviceName { get; set; } = string.Empty;

    [DmColumn("ip_address")]
    public IPAddress? IPAddress { get; set; }

    [DmColumn("mac_address")]
    public PhysicalAddress? MacAddress { get; set; }

    [DmColumn("subnet", providerDataType: "{postgresql:cidr}")]
    public object? Subnet { get; set; } // Explicit provider type for DDL
}

// Insert with network data
var device = new NetworkDevice
{
    DeviceName = "Main Router",
    IPAddress = IPAddress.Parse("192.168.1.1"),
    MacAddress = PhysicalAddress.Parse("00-11-22-33-44-55"),
    Subnet = IPNetwork.Parse("192.168.1.0/24") // CIDR notation
};

await connection.ExecuteAsync(
    "INSERT INTO network_devices (device_name, ip_address, mac_address, subnet) VALUES (@name, @ip, @mac, @subnet)",
    new { name = device.DeviceName, ip = device.IPAddress, mac = device.MacAddress, subnet = device.Subnet }
);

// Query with network data
var devices = await connection.QueryAsync<NetworkDevice>(
    "SELECT device_id, device_name, ip_address, mac_address, subnet FROM network_devices"
);

// Access network data
foreach (var dev in devices)
{
    Console.WriteLine($"{dev.DeviceName}:");
    Console.WriteLine($"  IP: {dev.IPAddress}");
    Console.WriteLine($"  MAC: {dev.MacAddress}");
    Console.WriteLine($"  Subnet: {dev.Subnet}");
}
```

::: tip PostgreSQL Native Types
On PostgreSQL, network types use native `inet`, `macaddr`, and `cidr` types for:
- Validation at the database level
- Specialized operators and functions
- Efficient storage and indexing

Other databases use string serialization with the same API.
:::

::: warning Property Type Matters for Both DDL and DML
The property type and/or `providerDataType` affects **both table creation (DDL) and querying (DML)**:

**Option 1 (Recommended):** Use the typed property:
```csharp
[DmColumn("subnet")]
public IPNetwork? Subnet { get; set; }
```
- ✅ **DDL:** Creates `cidr` column in PostgreSQL
- ✅ **DML:** Returns as `IPNetwork` on every provider (`.BaseAddress`, `.PrefixLength`, `.Contains()`)

`NpgsqlCidr` works the same way. Npgsql 10 marks it obsolete in favour of `IPNetwork`, and reads `cidr` as `IPNetwork` by default.

**Option 2:** Use `object?` with explicit provider data type:
```csharp
[DmColumn("subnet", providerDataType: "{postgresql:cidr}")]
public object? Subnet { get; set; }
```
- ✅ **DDL:** Creates `cidr` column in PostgreSQL
- ⚠️ **DML:** Returns whatever the driver returns: an `IPNetwork` on PostgreSQL with Npgsql 10, a string elsewhere. DapperMatic's type handlers apply to typed members only.

**Option 3 (Limited):** Use `object?` alone without `providerDataType`:
```csharp
[DmColumn("subnet")]
public object? Subnet { get; set; }
```
- ⚠️ **DDL:** Creates generic text column (cannot infer `cidr` from `object`)
- ⚠️ **DML:** Returns as **string** (only `.ToString()` available, no `.Address`/`.Netmask`)

**Recommendation:** Always use Option 1 or Option 2 for full functionality in both DDL and DML scenarios.
:::

**Supported Network Types** (4 total):
- `IPAddress` - IPv4 and IPv6 addresses
- `PhysicalAddress` - MAC addresses (Ethernet hardware addresses)
- `IPNetwork` - Network ranges in CIDR notation
- `NpgsqlCidr` - Network ranges in CIDR notation (requires the Npgsql package; obsolete from Npgsql 10, which recommends `IPNetwork`)

### Range Types Support

Store and query range values with bounds using PostgreSQL's powerful range types:

```csharp
using NpgsqlTypes; // For NpgsqlRange<T>

// Approach 1: Using typed properties (recommended for DDL)
public class PriceHistory
{
    [DmColumn("history_id")]
    public int HistoryId { get; set; }

    [DmColumn("product_name")]
    public string ProductName { get; set; } = string.Empty;

    [DmColumn("price_range")]
    public NpgsqlRange<decimal>? PriceRange { get; set; } // PostgreSQL: numrange

    [DmColumn("date_range")]
    public NpgsqlRange<DateOnly>? DateRange { get; set; } // PostgreSQL: daterange
}

// Approach 2: Using object with providerDataType (for DDL with object types)
public class PriceHistoryAlt
{
    [DmColumn("history_id")]
    public int HistoryId { get; set; }

    [DmColumn("product_name")]
    public string ProductName { get; set; } = string.Empty;

    [DmColumn("price_range", providerDataType: "{postgresql:numrange}")]
    public object? PriceRange { get; set; } // Explicit provider type for DDL

    [DmColumn("date_range", providerDataType: "{postgresql:daterange}")]
    public object? DateRange { get; set; } // Explicit provider type for DDL
}

// Create range values (requires Npgsql package)
var priceRange = new NpgsqlRange<decimal>(19.99m, true, false, 99.99m, true, false); // [19.99, 99.99)
var dateRange = new NpgsqlRange<DateOnly>(
    new DateOnly(2024, 1, 1), true, false,
    new DateOnly(2024, 12, 31), true, false
); // [2024-01-01, 2024-12-31)

// Insert with range data
await connection.ExecuteAsync(
    "INSERT INTO price_history (product_name, price_range, date_range) VALUES (@name, @price, @date)",
    new { name = "Laptop", price = priceRange, date = dateRange }
);

// Query with range data
var history = await connection.QueryAsync<PriceHistory>(
    "SELECT history_id, product_name, price_range, date_range FROM price_history"
);

// Access range data
foreach (var record in history)
{
    Console.WriteLine($"{record.ProductName}:");
    if (record.PriceRange != null)
    {
        Console.WriteLine($"  Price Range: [{record.PriceRange.Value.LowerBound}, {record.PriceRange.Value.UpperBound})");
    }
    if (record.DateRange != null)
    {
        Console.WriteLine($"  Date Range: [{record.DateRange.Value.LowerBound}, {record.DateRange.Value.UpperBound})");
    }
}
```

::: tip PostgreSQL Range Type Advantages
PostgreSQL's native range types provide:
- **Containment operators**: Check if a value is within a range (`@>`, `<@`)
- **Overlap detection**: Test if ranges overlap (`&&`)
- **Adjacency testing**: Check if ranges are adjacent (`-|-`)
- **Union and intersection**: Combine ranges (`+`, `*`)
- **GiST indexing**: Fast range queries with specialized indexes

Other databases use JSON serialization with the same API but without native database operators.
:::

::: warning Property Type Matters for Both DDL and DML
The property type and/or `providerDataType` affects **both table creation (DDL) and querying (DML)**:

**Option 1 (Recommended):** Use the typed property:
```csharp
[DmColumn("price_range")]
public NpgsqlRange<decimal>? PriceRange { get; set; }
```
- ✅ **DDL:** Creates `numrange` column in PostgreSQL
- ✅ **DML:** Returns as `NpgsqlRange<decimal>` with full API (`.LowerBound`, `.UpperBound`, etc.)

**Option 2:** Use `object?` with explicit provider data type:
```csharp
[DmColumn("price_range", providerDataType: "{postgresql:numrange}")]
public object? PriceRange { get; set; }
```
- ✅ **DDL:** Creates `numrange` column in PostgreSQL
- ✅ **DML:** Returns as `NpgsqlRange<decimal>` with full API (`.LowerBound`, `.UpperBound`, etc.)

**Option 3 (Limited):** Use `object?` alone without `providerDataType`:
```csharp
[DmColumn("price_range")]
public object? PriceRange { get; set; }
```
- ⚠️ **DDL:** Creates generic text column (cannot infer `numrange` from `object`)
- ⚠️ **DML:** Returns as **string** (only `.ToString()` available, no `.LowerBound`/`.UpperBound`)

**Recommendation:** Always use Option 1 or Option 2 for full functionality in both DDL and DML scenarios.
:::

**Supported Range Types** (6 total):
- `NpgsqlRange<int>` - Integer ranges (int4range) for whole numbers
- `NpgsqlRange<long>` - Long integer ranges (int8range) for large numbers
- `NpgsqlRange<decimal>` - **Numeric ranges (numrange)** for exact precision decimals
- `NpgsqlRange<DateOnly>` - Date ranges (daterange) for calendar dates
- `NpgsqlRange<DateTime>` - Timestamp ranges (tsrange) without timezone
- `NpgsqlRange<DateTimeOffset>` - Timestamp ranges (tstzrange) with timezone

::: warning Exact vs Approximate Precision
Range types use **exact precision** semantics:
- ✅ `NpgsqlRange<decimal>` → `numrange` (exact decimal arithmetic)
- ❌ `NpgsqlRange<double>` - **Not supported** (PostgreSQL has no float8range type)
- ❌ `NpgsqlRange<float>` - **Not supported** (PostgreSQL has no float4range type)

For floating-point ranges, use `decimal` to maintain exact precision and avoid rounding errors.
:::

### PostgreSQL Geometric Types Support

Store and query geometric shapes using PostgreSQL's native geometric types with WKT (Well-Known Text) fallback for other databases:

```csharp
using NpgsqlTypes; // For NpgsqlPoint, NpgsqlPolygon, etc.

// Approach 1: Using typed properties (recommended for DDL)
public class MapLocation
{
    [DmColumn("location_id")]
    public int LocationId { get; set; }

    [DmColumn("name")]
    public string Name { get; set; } = string.Empty;

    [DmColumn("coordinates")]
    public NpgsqlPoint? Coordinates { get; set; } // PostgreSQL: point, Others: WKT string

    [DmColumn("service_area")]
    public NpgsqlPolygon? ServiceArea { get; set; } // PostgreSQL: polygon, Others: WKT string
}

// Approach 2: Using object with providerDataType (for DDL with object types)
public class MapLocationAlt
{
    [DmColumn("location_id")]
    public int LocationId { get; set; }

    [DmColumn("name")]
    public string Name { get; set; } = string.Empty;

    [DmColumn("coordinates", providerDataType: "{postgresql:point}")]
    public object? Coordinates { get; set; } // Explicit provider type for DDL

    [DmColumn("service_area", providerDataType: "{postgresql:polygon}")]
    public object? ServiceArea { get; set; } // Explicit provider type for DDL
}

// Create geometric values (requires Npgsql package)
var location = new NpgsqlPoint(40.7128, -74.0060); // New York City

// Insert with geometric data
await connection.ExecuteAsync(
    "INSERT INTO map_locations (name, coordinates) VALUES (@name, @coords)",
    new { name = "NYC Office", coords = location }
);

// Query with geometric data
var locations = await connection.QueryAsync<MapLocation>(
    "SELECT location_id, name, coordinates FROM map_locations"
);

// Access geometric data
foreach (var loc in locations)
{
    if (loc.Coordinates != null)
    {
        Console.WriteLine($"{loc.Name}: ({loc.Coordinates.Value.X}, {loc.Coordinates.Value.Y})");
    }
}
```

::: warning Property Type Matters for Both DDL and DML
The property type and/or `providerDataType` affects **both table creation (DDL) and querying (DML)**:

**Option 1 (Recommended):** Use the typed property:
```csharp
[DmColumn("coordinates")]
public NpgsqlPoint? Coordinates { get; set; }
```
- ✅ **DDL:** Creates `point` column in PostgreSQL
- ✅ **DML:** Returns as `NpgsqlPoint` with full API (`.X`, `.Y`, etc.)

**Option 2:** Use `object?` with explicit provider data type:
```csharp
[DmColumn("coordinates", providerDataType: "{postgresql:point}")]
public object? Coordinates { get; set; }
```
- ✅ **DDL:** Creates `point` column in PostgreSQL
- ✅ **DML:** Returns as `NpgsqlPoint` with full API (`.X`, `.Y`, etc.)

**Option 3 (Limited):** Use `object?` alone without `providerDataType`:
```csharp
[DmColumn("coordinates")]
public object? Coordinates { get; set; }
```
- ⚠️ **DDL:** Creates generic text column (cannot infer `point` from `object`)
- ⚠️ **DML:** Returns as **string** (WKT format only, no `.X`/`.Y` properties)

**Recommendation:** Always use Option 1 or Option 2 for full functionality in both DDL and DML scenarios.
:::

**Supported PostgreSQL Geometric Types:**

| .NET Type | PostgreSQL Type | WKT Format (Other DBs) | Description |
|-----------|-----------------|------------------------|-------------|
| `NpgsqlPoint` | `point` | `POINT(x y)` | 2D point coordinate |
| `NpgsqlBox` | `box` | `POLYGON((x1 y1,x2 y1,x2 y2,x1 y2,x1 y1))` | Rectangle (opposite corners) |
| `NpgsqlCircle` | `circle` | `CIRCLE(x y, radius)` | Circle with center and radius |
| `NpgsqlLine` | `line` | `LINE(a b c)` | Infinite line (Ax + By + C = 0) |
| `NpgsqlLSeg` | `lseg` | `LINESTRING(x1 y1, x2 y2)` | Line segment (2 points) |
| `NpgsqlPath` | `path` | `LINESTRING(...)` or `POLYGON((...))` | Open or closed path |
| `NpgsqlPolygon` | `polygon` | `POLYGON((x1 y1, x2 y2, ..., x1 y1))` | Closed polygon |

::: tip WKT Format
**WKT (Well-Known Text)** is an ISO standard text format for representing geometric objects. On PostgreSQL, DapperMatic uses native geometric types for 10-50x better performance. On other databases (SQL Server, MySQL, SQLite), geometric data is automatically converted to WKT strings for storage and retrieval.

Learn more: [WKT on Wikipedia](https://en.wikipedia.org/wiki/Well-known_text_representation_of_geometry)
:::

## Complete Example

Here's a complete example showing DDL schema creation and DML query usage together:

```csharp
using Dapper;
using MJCZone.DapperMatic;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.TypeMapping;
using Microsoft.Data.SqlClient;

// Initialize DapperMatic type mapping once at startup
DapperMaticTypeMapping.Initialize();

using var connection = new SqlConnection(connectionString);
await connection.OpenAsync();

// 1. DDL: Create table using DapperMatic
var table = new DmTable
{
    TableName = "products",
    Columns =
    [
        new DmColumn("product_id", typeof(int), isPrimaryKey: true, isAutoIncrement: true),
        new DmColumn("product_name", typeof(string), length: 255),
        new DmColumn("unit_price", typeof(decimal), precision: 10, scale: 2),
        new DmColumn("stock_quantity", typeof(int)),
    ]
};

await connection.CreateTableIfNotExistsAsync(table);

// 2. DML: Insert data using Dapper
await connection.ExecuteAsync(
    @"INSERT INTO products (product_name, unit_price, stock_quantity)
      VALUES (@name, @price, @quantity)",
    new { name = "Widget", price = 19.99m, quantity = 100 }
);

// 3. DML: Query with mapped class
public class Product
{
    [DmColumn("product_id")]
    public int ProductId { get; set; }

    [DmColumn("product_name")]
    public string ProductName { get; set; } = string.Empty;

    [DmColumn("unit_price")]
    public decimal UnitPrice { get; set; }

    [DmColumn("stock_quantity")]
    public int StockQuantity { get; set; }

    [DmIgnore]
    public decimal TotalValue => UnitPrice * StockQuantity;
}

var products = await connection.QueryAsync<Product>(
    "SELECT product_id, product_name, unit_price, stock_quantity FROM products"
);

foreach (var product in products)
{
    Console.WriteLine($"{product.ProductName}: ${product.UnitPrice} x {product.StockQuantity} = ${product.TotalValue}");
}
```

## Framework Interoperability

DapperMatic's attribute support enables seamless migration from other frameworks:

### Migrating from EF Core

If you're migrating from Entity Framework Core, your existing entity classes work without changes:

```csharp
// Existing EF Core entity - works immediately with DapperMatic
[Table("users")]
public class User
{
    [Key]
    [Column("user_id")]
    public int UserId { get; set; }

    [Column("username")]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [NotMapped]
    public string DisplayName { get; set; } = string.Empty;
}

// After DapperMaticTypeMapping.Initialize(), Dapper queries work:
var users = await connection.QueryAsync<User>("SELECT user_id, username FROM users");
```

### Using ServiceStack.OrmLite Models

ServiceStack.OrmLite models are also supported:

```csharp
// ServiceStack.OrmLite model
[Alias("customers")]
public class Customer
{
    [PrimaryKey]
    [Alias("customer_id")]
    public int CustomerId { get; set; }

    [Alias("company_name")]
    public string CompanyName { get; set; } = string.Empty;

    [Ignore]
    public string Notes { get; set; } = string.Empty;
}

// Works with Dapper after initialization
var customers = await connection.QueryAsync<Customer>(
    "SELECT customer_id, company_name FROM customers"
);
```

## Best Practices

### 1. Initialize Once, Early

Initialize DapperMatic type mapping as early as possible in your application lifecycle:

```csharp
// ASP.NET Core
var builder = WebApplication.CreateBuilder(args);

// Initialize before registering other services
DapperMaticTypeMapping.Initialize();

builder.Services.AddControllers();
// ... other services

var app = builder.Build();
```

### 2. Use Consistent Attribute Style

Choose one attribute style and use it consistently across your application:

```csharp
// Good: Consistent use of DmColumn
public class Order
{
    [DmColumn("order_id")]
    public int OrderId { get; set; }

    [DmColumn("customer_id")]
    public int CustomerId { get; set; }
}

// Avoid: Mixing attribute types unnecessarily
public class Order
{
    [DmColumn("order_id")]     // DapperMatic
    public int OrderId { get; set; }

    [Column("customer_id")]    // EF Core
    public int CustomerId { get; set; }
}
```

### 3. Document Ignored Properties

Make it clear when properties are not mapped from the database:

```csharp
public class Product
{
    [DmColumn("product_id")]
    public int ProductId { get; set; }

    [DmColumn("unit_price")]
    public decimal UnitPrice { get; set; }

    [DmColumn("quantity")]
    public int Quantity { get; set; }

    /// <summary>
    /// Calculated property - not stored in database
    /// </summary>
    [DmIgnore]
    public decimal TotalValue => UnitPrice * Quantity;
}
```

### 4. Leverage Records for Immutability

Use records for read-only query results:

```csharp
// Immutable query result
public record ProductSummary(
    [property: DmColumn("product_id")] int ProductId,
    [property: DmColumn("product_name")] string ProductName,
    [property: DmColumn("total_sales")] decimal TotalSales
);

var summary = await connection.QueryAsync<ProductSummary>(
    @"SELECT p.product_id, p.product_name, SUM(oi.unit_price * oi.quantity) as total_sales
      FROM products p
      JOIN order_items oi ON p.product_id = oi.product_id
      GROUP BY p.product_id, p.product_name"
);
```

## Troubleshooting

### Column Not Mapping

**Problem**: Query returns data but properties are not populated.

**Solution**: Ensure column names in SQL match either:
1. The attribute name: `[DmColumn("user_id")]`
2. The property name (case-insensitive): `public int UserId` matches `user_id`

```csharp
// Won't work - column name mismatch
[DmColumn("user_id")]
public int UserId { get; set; }

var users = await connection.QueryAsync<User>("SELECT id FROM users"); // "id" != "user_id"

// Fix: Use correct column name in query
var users = await connection.QueryAsync<User>("SELECT user_id FROM users");
```

### Record Constructor Not Called

**Problem**: Record properties are null/default after query.

**Solution**: Ensure `EnableRecordSupport = true` (default) and column names match constructor parameters:

```csharp
// Record constructor parameter names must match columns (case-insensitive)
public record Product(int Id, string Name, decimal Price);

// Query column names should match constructor parameter names
var products = await connection.QueryAsync<Product>(
    "SELECT id, name, price FROM products" // Matches: Id, Name, Price
);
```

### Initialization Not Applied

**Problem**: Attributes are ignored, columns not mapped.

**Solution**: Ensure `DapperMaticTypeMapping.Initialize()` is called before any Dapper queries:

```csharp
// Wrong order
var users = await connection.QueryAsync<User>("SELECT * FROM users");
DapperMaticTypeMapping.Initialize(); // Too late!

// Correct order
DapperMaticTypeMapping.Initialize();
var users = await connection.QueryAsync<User>("SELECT * FROM users"); // Works!
```

## Performance Considerations

- **Initialization**: Type mapping initialization happens once - there's no per-query overhead
- **Caching**: Property mappings are cached after first use
- **No Reflection at Query Time**: Mapping decisions are made once and reused
- **Same Performance as Dapper**: After initialization, query performance is identical to standard Dapper

## Limitations

1. **Global State**: Type mapping affects all Dapper queries in the application after initialization
2. **One Mapping Per Type**: Each property can only have one active column mapping
3. **No Dynamic Mapping**: Column mappings are determined at initialization, not at query time
4. **Constructor Matching**: For records, ALL constructor parameters must match available columns

## What's Next?

- [Data Annotations Reference](/guide/data-annotations) - Complete list of supported attributes
- [Type Mapping Reference](/guide/providers#data-type-mapping) - .NET to SQL type conversions
- [Extension Methods](/guide/extension-methods/) - DDL operations reference

## Related Topics

- [Database Providers](/guide/providers) - Supported databases and type mappings
- [Data Annotations](/guide/data-annotations) - Attribute reference guide
- [Models](/guide/models) - Working with DmTable and DmColumn
