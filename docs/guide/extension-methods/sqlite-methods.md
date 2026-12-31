# SQLite Methods

`db.Sqlite()` has the methods for features that DapperMatic handles separately for SQLite: triggers. On any other database it throws `NotSupportedException`.

```csharp
var sqlite = db.Sqlite();
```

All methods accept a transaction (`tx`) and a `cancellationToken` as the last arguments. If the connection already has a transaction, pass it.

To learn how triggers differ between databases, and to declare them on your models instead, see [Triggers](../triggers).

## Triggers

| Method | What it does |
|--------|--------------|
| `DoesTriggerExistAsync` | Checks whether a trigger exists. |
| `GetTriggerAsync` | Gets one trigger, or `null`. |
| `GetTriggersAsync` | Gets the triggers of a table. The name filter accepts `*`. |
| `GetTriggerNamesAsync` | Gets their names. |
| `CreateTriggerIfNotExistsAsync` | Creates a trigger. |
| `AlterTriggerIfExistsAsync` | Changes a trigger to match the one you give. |
| `RenameTriggerIfExistsAsync` | Renames a trigger. |
| `DropTriggerIfExistsAsync` | Drops a trigger. |

```csharp
await sqlite.CreateTriggerIfNotExistsAsync<Order>(
    "orders_log",
    DmSqliteTriggerTiming.After,
    DmSqliteTriggerEvent.Update,
    "INSERT INTO order_log (order_id) VALUES (NEW.id);"
);
await sqlite.DropTriggerIfExistsAsync<Order>("orders_log");
```

For a condition or a list of columns, pass a `DmSqliteTrigger` with `when` or `updateOf`.
