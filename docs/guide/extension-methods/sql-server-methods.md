# SQL Server Methods

`db.SqlServer()` has the methods for features that only SQL Server has: security policies, permissions, roles, logins, users, triggers and functions. On any other database it throws `NotSupportedException`.

```csharp
var ms = db.SqlServer();
```

All methods accept a transaction (`tx`) and a `cancellationToken` as the last arguments. If the connection already has a transaction, pass it.

To learn what policies do, and to declare them on your models instead, see [Row-Level Security](../row-level-security#sql-server).

## Policies

| Method | What it does |
|--------|--------------|
| `DoesPolicyExistAsync` | Checks whether a policy exists. |
| `GetPolicyAsync` | Gets one policy, or `null`. |
| `GetPoliciesAsync` | Gets the policies of a table. The name filter accepts `*`. |
| `GetPolicyNamesAsync` | Gets their names. |
| `CreatePolicyIfNotExistsAsync` | Creates a policy, and a function for each condition. |
| `AlterPolicyIfExistsAsync` | Changes a policy to match the one you give. |
| `SetPolicyEnabledIfExistsAsync` | Turns a policy on or off. |
| `RenamePolicyIfExistsAsync` | Renames a policy. |
| `DropPolicyIfExistsAsync` | Drops a policy, and the functions that DapperMatic created for it. |

Name the table with its model, with a `Type`, or with a schema and a table name:

```csharp
const string ownOrg = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)";

await ms.CreatePolicyIfNotExistsAsync<Project>("projects_policy", filter: ownOrg, block: ownOrg);
await ms.SetPolicyEnabledIfExistsAsync(typeof(Project), "projects_policy", isEnabled: false);
bool exists = await ms.DoesPolicyExistAsync("dbo", "projects", "projects_policy");
```

You can also give the create method a `DmSqlServerPolicy`. The alter method always takes one:

```csharp
await ms.AlterPolicyIfExistsAsync<Project>(new DmSqlServerPolicy("projects_policy", filter: ownOrg, blockInsert: ownOrg));
```

A `DmSqlServerPolicy` has these properties:

| Property | Contents |
|----------|----------|
| `Name` | The name of the policy |
| `Filter` | The condition for the rows that a user can see |
| `Block` | The condition for the rows that a user can write |
| `BlockInsert`, `BlockUpdate`, `BlockUpdateBefore`, `BlockDelete` | The condition for one kind of write |
| `IsEnabled` | Whether SQL Server applies the policy |

Note the following:

- **For a policy that you wrote by hand, the get methods return the function call** as the condition, such as `[rls].[own_org]([organization_id])`.
- **A policy can protect more than one table.** DapperMatic does not change or drop such a policy, because the other tables would lose their protection.
- **`DropTableIfExistsAsync` also drops the policy of the table**, unless the policy protects other tables too.

## Permissions

| Method | What it does |
|--------|--------------|
| `DoesGrantExistAsync` | Checks whether a role or user has all the permissions that you name. |
| `GetGrantAsync` | Gets the permissions of one role or user on a table, or `null`. |
| `GetGrantsAsync` | Gets the permissions of everyone on a table. |
| `GrantAsync` | Gives permissions. |
| `DoesDenialExistAsync` | Checks whether all the permissions that you name are denied. |
| `GetDenialAsync` | Gets the permissions that one role or user is denied, or `null`. |
| `GetDenialsAsync` | Gets the permissions that anyone is denied on a table. |
| `DenyAsync` | Denies permissions. |
| `RevokeAsync` | Takes away permissions, or a denial of them. |

```csharp
await ms.GrantAsync<Project>("app", DmSqlServerTablePrivileges.ReadWrite);
await ms.DenyAsync<Project>("app", DmSqlServerTablePrivileges.Delete);
```

A denial counts for more than any permission, also one that the user has through a role. `GrantAsync` replaces a denial.

The get methods return a `DmSqlServerGrant` with the `Role` and its `Privileges`. They show only the permissions that the role or user was given itself. They do not show permissions through another role or on the whole schema.

## Roles

| Method | What it does |
|--------|--------------|
| `DoesRoleExistAsync` | Checks whether a role exists. |
| `GetRoleAsync` | Gets one role, or `null`. |
| `GetRolesAsync` | Gets all roles, except the ones that SQL Server has itself. |
| `GetRoleNamesAsync` | Gets their names. |
| `CreateRoleIfNotExistsAsync` | Creates a role. |
| `AlterRoleIfExistsAsync` | Changes the owner of a role. |
| `RenameRoleIfExistsAsync` | Renames a role. |
| `DropRoleIfExistsAsync` | Removes the members of a role and drops it. |
| `DoesRoleMemberExistAsync` | Checks whether a user or role is a member. |
| `GetRoleMemberNamesAsync` | Gets the names of the members. |
| `AddRoleMemberIfNotExistsAsync` | Adds a member. |
| `RemoveRoleMemberIfExistsAsync` | Removes a member. |

```csharp
await ms.CreateRoleIfNotExistsAsync("app");
await ms.AddRoleMemberIfNotExistsAsync("app", "app_user");
```

A role belongs to one database. A `DmSqlServerRole` has a `Name` and an `Owner`.

## Logins and users

A login is an account on the server, and it connects with a password. A user belongs to one database, and it gets the permissions there. A login needs a user in each database that it works in.

| Login method | User method | What it does |
|--------------|-------------|--------------|
| `DoesLoginExistAsync` | `DoesUserExistAsync` | Checks whether it exists. |
| `GetLoginAsync` | `GetUserAsync` | Gets one, or `null`. |
| `GetLoginsAsync` | `GetUsersAsync` | Gets all, except the ones that SQL Server has itself. |
| `GetLoginNamesAsync` | `GetUserNamesAsync` | Gets their names. |
| `CreateLoginIfNotExistsAsync` | `CreateUserIfNotExistsAsync` | Creates one. |
| `AlterLoginIfExistsAsync` | `AlterUserIfExistsAsync` | Changes one. |
| `RenameLoginIfExistsAsync` | `RenameUserIfExistsAsync` | Renames one. |
| `DropLoginIfExistsAsync` | `DropUserIfExistsAsync` | Drops one. |

```csharp
await ms.CreateLoginIfNotExistsAsync("app_login", password, defaultDatabase: "shop");
await ms.CreateUserIfNotExistsAsync("app_user", "app_login", defaultSchema: "dbo");
await ms.AlterLoginIfExistsAsync(new DmSqlServerLogin("app_login", isEnabled: false)); // keeps the password
```

A `DmSqlServerLogin` has the properties `Name`, `DefaultDatabase`, `IsEnabled` and `ChecksPasswordPolicy`. `Password` is always `null` when you read a login. A `DmSqlServerUser` has a `Name`, a `LoginName` and a `DefaultSchema`.

Note the following:

- **The methods see only logins with a password.** They do not see Windows or Microsoft Entra accounts.
- **SQL Server does not write the password in its traces.** The password is in the SQL statement, so do not log the statements of your application.
- **When you drop a login, its users stay.** Drop them too.
- **Your connection needs permission.** For logins, this is `ALTER ANY LOGIN`. For users and roles, it is the role `db_owner`.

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
await ms.CreateTriggerIfNotExistsAsync<Order>(
    "orders_log",
    DmSqlServerTriggerTiming.After,
    DmSqlServerTriggerEvents.Update,
    "INSERT INTO order_log (order_id) SELECT id FROM inserted;"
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
await ms.CreateFunctionIfNotExistsAsync(new DmSqlServerFunction(
    "app",
    "full_name",
    returns: "nvarchar(200)",
    body: "RETURN @first + N' ' + @last",
    parameters: "@first nvarchar(100), @last nvarchar(100)"
));
```

DapperMatic does not check the SQL of a function. Never put text from a user in it. `{schema}` in the SQL stands for the schema of the function. You can also declare functions [with attributes](../data-annotations#functions), and let the [migrator](../migrations#views-functions-and-sequences) manage them.

The value of `returns` decides which kind of function you get:

| `returns` | `body` |
|-----------|--------|
| A type, such as `int` | The statements, without `BEGIN` and `END` |
| `TABLE` | One query |
| `@result TABLE (id int)` | The statements that fill `@result` |

If you change a function that returns a value into one that returns a table, or the other way round, SQL Server cannot alter it. DapperMatic drops it and creates it again, and its permissions are lost.
