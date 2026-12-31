# MySQL Methods

`db.MySql()` has the methods for features that only MySQL and MariaDB have: filtered views, permissions, session value functions, roles, users, triggers and functions. On any other database it throws `NotSupportedException`.

```csharp
var my = db.MySql(); // MariaDB too
```

All methods accept a transaction (`tx`) and a `cancellationToken` as the last arguments. MySQL and MariaDB commit each of these changes immediately, so a transaction does not undo them.

The methods for tables, views and functions take a schema name first, as on the other databases. MySQL has no schemas, so pass `null`.

## Filtered views

A filtered view shows some of the rows of a table. It takes the place of a row-level security policy. To learn how to use it, and to declare it on your models instead, see [Row-Level Security](../row-level-security#mysql-and-mariadb).

| Method | What it does |
|--------|--------------|
| `DoesFilteredViewExistAsync` | Checks whether a filtered view exists. |
| `GetFilteredViewAsync` | Gets one, or `null`. |
| `GetFilteredViewsAsync` | Gets the filtered views of a table. The name filter accepts `*`. |
| `GetFilteredViewNamesAsync` | Gets their names. |
| `CreateFilteredViewIfNotExistsAsync` | Creates one. |
| `AlterFilteredViewIfExistsAsync` | Changes one, and gives it the columns that the table has now. |
| `RenameFilteredViewIfExistsAsync` | Renames one. Give the permissions again on the new name. |
| `DropFilteredViewIfExistsAsync` | Drops one. |

```csharp
await my.CreateFilteredViewIfNotExistsAsync<Project>("my_projects", "organization_id = current_org_id()");
await my.AlterFilteredViewIfExistsAsync<Project>(new DmMySqlFilteredView("my_projects", "organization_id = current_org_id() AND is_open = 1"));
```

A `DmMySqlFilteredView` has the properties `Name`, `Where` and `CheckWrites`. If `CheckWrites` is `true`, users can write only rows that they can see through the view.

These methods see only the views that they created. They do not change a view that you created in another way. For other views, use the normal [view methods](./view-methods).

`DropTableIfExistsAsync` also drops the filtered views of the table.

## Permissions

| Method | What it does |
|--------|--------------|
| `DoesGrantExistAsync` | Checks whether a role or user has all the permissions that you name. |
| `GetGrantAsync` | Gets the permissions of one role or user on a table or view, or `null`. |
| `GetGrantsAsync` | Gets the permissions of everyone on a table or view. |
| `GrantAsync` | Gives permissions. |
| `RevokeAsync` | Takes permissions away. |

```csharp
await my.GrantAsync(null, "my_projects", "app", DmMySqlTablePrivileges.ReadWrite);
```

A user can have a host, such as `app@10.%`. Without a host, the user can connect from everywhere.

The get methods return a `DmMySqlGrant` with the `Role` and its `Privileges`. They do not show permissions through a role, or on the whole database. To see the permissions of other users, your connection must be able to read the `mysql` database.

## Session value functions

A session value function returns a value that you set with [DmSession](../row-level-security#setting-the-values). Filtered views compare rows with it.

| Method | What it does |
|--------|--------------|
| `DoesSessionValueFunctionExistAsync` | Checks whether a function exists. |
| `GetSessionValueFunctionAsync` | Gets one function, or `null`. |
| `GetSessionValueFunctionsAsync` | Gets all of them. |
| `GetSessionValueFunctionNamesAsync` | Gets their names. |
| `CreateSessionValueFunctionIfNotExistsAsync` | Creates a function. |
| `RenameSessionValueFunctionIfExistsAsync` | Renames a function. Views that use it stop working, so change them too. |
| `DropSessionValueFunctionIfExistsAsync` | Drops a function. Views that use it stop working. |

```csharp
await my.CreateSessionValueFunctionIfNotExistsAsync(null, "current_org_id", "organization_id", typeof(Guid));
```

A `DmMySqlSessionValueFunction` has the properties `FunctionName`, `SessionValueName` and `SqlType`. The type can be `Guid`, `string`, `short`, `int`, `long`, `decimal` or `DateOnly`. These methods see only functions that do nothing except return one session value.

## Roles

MySQL has roles from version 8.0. On MySQL 5.7, the create method throws `NotSupportedException`, and the get methods find nothing.

| Method | What it does |
|--------|--------------|
| `DoesRoleExistAsync` | Checks whether a role exists. |
| `GetRoleAsync` | Gets one role, or `null`. |
| `GetRolesAsync` | Gets all roles. |
| `GetRoleNamesAsync` | Gets their names. |
| `CreateRoleIfNotExistsAsync` | Creates a role. |
| `RenameRoleIfExistsAsync` | Renames a role. |
| `DropRoleIfExistsAsync` | Drops a role. |
| `DoesRoleMemberExistAsync` | Checks whether a user or role is a member. |
| `GetRoleMemberNamesAsync` | Gets the names of the members. |
| `AddRoleMemberIfNotExistsAsync` | Adds a member. |
| `RemoveRoleMemberIfExistsAsync` | Removes a member. |

```csharp
await my.CreateRoleIfNotExistsAsync("app_role");
await my.AddRoleMemberIfNotExistsAsync("app_role", "app");
```

Note the following:

- **Every database on the server has the same roles and users.**
- **A role has only a name**, so there is no alter method.
- **MySQL renames a role only while it has no members.** MariaDB cannot rename a role, and the method throws `NotSupportedException`.
- **A new member has the permissions as soon as it connects.** `AddRoleMemberIfNotExistsAsync` makes the role a default role of the user. MariaDB allows only one default role. If the user already has one, the method throws an exception and changes nothing. Pass `isDefault: false` to add the member anyway. The user must then run `SET ROLE`.
- **On MariaDB, the account that creates a role is also a member of it.**

## Users

| Method | What it does |
|--------|--------------|
| `DoesUserExistAsync` | Checks whether a user exists. |
| `GetUserAsync` | Gets one user, or `null`. |
| `GetUsersAsync` | Gets all users, except the ones that the server has itself. |
| `GetUserNamesAsync` | Gets their names. |
| `CreateUserIfNotExistsAsync` | Creates a user. |
| `AlterUserIfExistsAsync` | Changes the password, or locks or unlocks the user. |
| `RenameUserIfExistsAsync` | Renames a user. |
| `DropUserIfExistsAsync` | Drops a user. |

```csharp
await my.CreateUserIfNotExistsAsync("app@10.%", password);
await my.AlterUserIfExistsAsync(new DmMySqlUser("app@10.%", isLocked: true)); // keeps the password
```

A `DmMySqlUser` has a `Name` and the property `IsLocked`. `Password` is always `null` when you read a user.

Note the following:

- **The name can contain a host.** If the user name itself contains `@`, always write the host too: `me@example.com@%`.
- **The password does not appear in the logs of the server.** MySQL hides it. MariaDB does not, so DapperMatic sends it only the hash.
- **Your connection needs permission.** This is `CREATE USER`, and read access to the `mysql` database.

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
await my.CreateTriggerIfNotExistsAsync<Order>(
    "orders_log",
    DmMySqlTriggerTiming.After,
    DmMySqlTriggerEvents.Update,
    "INSERT INTO order_log (order_id) VALUES (NEW.id);"
);
```

Name the table with its model, a `Type`, or a schema and a table name. To learn how triggers differ between databases, and to declare them on your models instead, see [Triggers](../triggers).

## Functions

| Method | What it does |
|--------|--------------|
| `DoesFunctionExistAsync` | Checks whether a function exists. |
| `GetFunctionAsync` | Gets one function, or `null`. |
| `GetFunctionsAsync` | Gets the functions of a schema. The name filter accepts `*`. |
| `GetFunctionNamesAsync` | Gets their names. |
| `CreateFunctionIfNotExistsAsync` | Creates a function. |
| `AlterFunctionIfExistsAsync` | Changes a function to match the one you give. |
| `RenameFunctionIfExistsAsync` | Renames a function. |
| `DropFunctionIfExistsAsync` | Drops a function. |

```csharp
await my.CreateFunctionIfNotExistsAsync(new DmMySqlFunction(
    null,
    "full_name",
    returns: "varchar(200)",
    body: "RETURN CONCAT(first_name, ' ', last_name)",
    parameters: "first_name varchar(100), last_name varchar(100)",
    isDeterministic: true
));
```

DapperMatic does not check the SQL of a function. Never put text from a user in it. `{schema}` in the SQL stands for the schema of the function. You can also declare functions [with attributes](../data-annotations#functions), and let the [migrator](../migrations#views-functions-and-sequences) manage them.

- **MySQL can refuse a function while binary logging is on.** To prevent this, set `isDeterministic` to `true`, or `dataAccess` to `NoSql` or `ReadsSqlData`, if that is correct for your function. If your user does not have the `SUPER` privilege, the administrator must also turn on `log_bin_trust_function_creators`.
- **Changing or renaming a function drops it and creates it again.** DapperMatic gives the permissions on the function to the new one, if your user can read the table `mysql.procs_priv`. Otherwise they are lost. If your user can read them but not give them, the change is refused. DapperMatic creates the new one under a temporary name first, so an error in the SQL does not cost you the old one.
- **The new function keeps the account of the old one.** If that is another account than yours, you need the privilege `SET_ANY_DEFINER` (`SET_USER_ID` before MySQL 8.2, `SET USER` on MariaDB, `SUPER` on MySQL 5.7).
