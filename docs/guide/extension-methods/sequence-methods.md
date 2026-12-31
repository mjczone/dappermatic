# Sequence Methods

A sequence gives out numbers, one after the other. It belongs to no table, so several tables can take their numbers from the same sequence.

PostgreSQL, SQL Server and MariaDB have sequences. MySQL and SQLite do not. For a table that numbers its own rows, use an [auto-increment column](../data-annotations#auto-increment-columns) instead. It works on every database.

```csharp
if (await db.SupportsSequencesAsync())
{
    await db.CreateSequenceIfNotExistsAsync("app", "invoice_numbers", startValue: 1000);
}
```

You can also describe a sequence with a class. The [migrator](../migrations#views-functions-and-sequences) can then manage it:

```csharp
[DmSequence("app", "invoice_numbers", startValue: 1000)]
public class InvoiceNumbers { }

await db.CreateSequenceIfNotExistsAsync<InvoiceNumbers>();
```

## Methods

| Method | What it does |
|--------|--------------|
| `SupportsSequencesAsync` | Checks whether the database has sequences. |
| `DoesSequenceExistAsync` | Checks whether a sequence exists. |
| `GetSequenceAsync` | Gets one sequence, or `null`. |
| `GetSequencesAsync` | Gets the sequences of a schema. The name filter accepts `*`. |
| `GetSequenceNamesAsync` | Gets their names. |
| `CreateSequenceIfNotExistsAsync` | Creates a sequence, from a class, a `DmSequence`, or parameters. |
| `AlterSequenceIfExistsAsync` | Changes a sequence to match a class or a `DmSequence`. |
| `RenameSequenceIfExistsAsync` | Renames a sequence. |
| `DropSequenceIfExistsAsync` | Drops a sequence. |

All methods accept a transaction (`tx`) and a `cancellationToken` as the last arguments. On MySQL and SQLite, `CreateSequenceIfNotExistsAsync` throws `NotSupportedException`. The other methods find no sequence there, and return `false`, `null` or an empty list.

On PostgreSQL, `GetSequencesAsync` and `GetSequenceNamesAsync` leave out sequences that belong to a column, such as those of `serial` columns. The other methods find them by name.

## Properties

A `DmSequence` and the `[DmSequence]` attribute have the same properties:

| Property | Default | Contents |
|----------|---------|----------|
| `SchemaName`, `SequenceName` | The default schema, and the name of the class | The name |
| `StartValue` | `1`, or `-1` for a sequence that counts down | The first number |
| `IncrementBy` | `1` | The step between two numbers. A negative step counts down. |
| `MinValue` | `1`, or the lowest number of the type for a sequence that counts down | The lowest number |
| `MaxValue` | The highest number of the type, or `-1` for a sequence that counts down | The highest number |
| `IsCycling` | `false` | Whether the sequence starts again after its last number |
| `CacheSize` | The default of the database | How many numbers the server prepares in memory. If the server stops, it can skip these numbers. |
| `DotnetType` | `long` | The type of the numbers |
| `PreviousNames` | None | Earlier names. The migrator renames a sequence that still has one of them. |

## Using a sequence

Take a number with the SQL of your database, or use it as the default of a column:

| Database | SQL |
|----------|-----|
| PostgreSQL | `nextval('app.invoice_numbers')` |
| SQL Server | `NEXT VALUE FOR app.invoice_numbers` |
| MariaDB | `NEXT VALUE FOR invoice_numbers` |

## Rules

- **Changing a sequence does not start it again.** PostgreSQL and MariaDB save a new `StartValue`, but only use it when you restart the sequence yourself. The numbers in the cache are skipped.
- **SQL Server does not save a new `StartValue`.** It also refuses limits that do not include the old one.
- **SQL Server cannot change the type of a sequence.** Drop it and create it again.
- **PostgreSQL and SQL Server refuse to drop a sequence that a default uses.** SQL Server also refuses to rename it. MariaDB itself would allow both, and inserts into that table would then fail. DapperMatic therefore refuses them there.
