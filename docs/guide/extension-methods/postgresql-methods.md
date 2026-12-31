# PostgreSQL Methods

`db.PostgreSql()` has the methods for features that only PostgreSQL has: policies, exclusion constraints, enums, domains, extensions, grants, roles, session value functions and security-invoker views. On any other database it throws `NotSupportedException`.

```csharp
var pg = db.PostgreSql();
```

All methods accept a transaction (`tx`) and a `cancellationToken` as the last arguments. If the connection already has a transaction, pass it.

To learn what policies do, and to declare them on your models instead, see [Row-Level Security](../row-level-security).

## Policies

| Method | What it does |
|--------|--------------|
| `DoesPolicyExistAsync` | Checks whether a policy exists. |
| `GetPolicyAsync` | Gets one policy, or `null`. |
| `GetPoliciesAsync` | Gets the policies of a table. The name filter accepts `*`. |
| `GetPolicyNamesAsync` | Gets their names. |
| `CreatePolicyIfNotExistsAsync` | Creates a policy, and turns on row-level security for the table. |
| `AlterPolicyIfExistsAsync` | Changes a policy to match the one you give. |
| `RenamePolicyIfExistsAsync` | Renames a policy. |
| `DropPolicyIfExistsAsync` | Drops a policy. |
| `GetRowSecurityAsync` | Tells you whether row-level security is on, and whether it also applies to the owner. |
| `SetRowSecurityAsync` | Turns row-level security on or off. With `isForced`, it also applies to the owner. |

Name the table with its model, with a `Type`, or with a schema and a table name:

```csharp
await pg.CreatePolicyIfNotExistsAsync<Project>(
    "org_read",
    "organization_id = current_org_id()",
    command: DmPostgreSqlPolicyCommand.Select
);
await pg.DropPolicyIfExistsAsync(typeof(Project), "org_read");
bool exists = await pg.DoesPolicyExistAsync("public", "projects", "org_read");
```

You can also give the create method a `DmPostgreSqlPolicy`. The alter method always takes one:

```csharp
var policy = new DmPostgreSqlPolicy("org_member", "organization_id = current_org_id()", "organization_id = current_org_id()");
if (!await pg.CreatePolicyIfNotExistsAsync<Project>(policy))
{
    await pg.AlterPolicyIfExistsAsync<Project>(policy);
}
```

A `DmPostgreSqlPolicy` has these properties:

| Property | Contents |
|----------|----------|
| `Name` | The name of the policy |
| `Using` | The condition for the rows that a role can see |
| `WithCheck` | The condition for the rows that a role can write |
| `Command` | `All`, `Select`, `Insert`, `Update` or `Delete` |
| `Roles` | The roles that the policy is for. Empty means every role. |
| `IsRestrictive` | `true` if a row must meet this policy as well as the others |

PostgreSQL stores each condition in its own words. The text that you read back can therefore be different from the text that you wrote.

## Exclusion constraints

| Method | What it does |
|--------|--------------|
| `DoesExclusionConstraintExistAsync` | Checks whether an exclusion constraint exists. |
| `GetExclusionConstraintAsync` | Gets one constraint, or `null`. |
| `GetExclusionConstraintsAsync` | Gets the exclusion constraints of a table. The name filter accepts `*`. |
| `GetExclusionConstraintNamesAsync` | Gets their names. |
| `CreateExclusionConstraintIfNotExistsAsync` | Creates a constraint. |
| `AlterExclusionConstraintIfExistsAsync` | Replaces a constraint with the one you give, in one transaction. |
| `RenameExclusionConstraintIfExistsAsync` | Renames a constraint. |
| `DropExclusionConstraintIfExistsAsync` | Drops a constraint. |

Give the SQL that follows `EXCLUDE`:

```csharp
await pg.CreateExclusionConstraintIfNotExistsAsync<Booking>(
    "ex_bookings_room",
    "USING gist (room_id WITH =, during WITH &&)"
);
```

PostgreSQL refuses to create the constraint when existing rows break it. You can also [declare the constraint on your model](../data-annotations#exclusion-constraints-on-postgresql).

## Enums, domains and extensions

| Method | What it does |
|--------|--------------|
| `DoesEnumExistAsync`, `DoesDomainExistAsync`, `DoesExtensionExistAsync` | Checks whether it exists. |
| `GetEnumAsync`, `GetDomainAsync`, `GetExtensionAsync` | Gets one, or `null`. |
| `GetEnumsAsync`, `GetDomainsAsync`, `GetExtensionsAsync` | Gets those of a schema, or all installed extensions. The name filter accepts `*`. |
| `GetEnumNamesAsync`, `GetDomainNamesAsync`, `GetExtensionNamesAsync` | Gets their names. |
| `CreateEnumIfNotExistsAsync`, `CreateDomainIfNotExistsAsync`, `CreateExtensionIfNotExistsAsync` | Creates it. |
| `AlterEnumIfExistsAsync` | Adds and renames values, and creates or drops the casts. |
| `AlterDomainIfExistsAsync` | Changes the check, the default and `NOT NULL`. |
| `AlterExtensionIfExistsAsync` | Moves the extension to another schema, or updates it to another version. |
| `RenameEnumIfExistsAsync`, `RenameDomainIfExistsAsync` | Renames it. PostgreSQL cannot rename an extension. |
| `DropEnumIfExistsAsync`, `DropDomainIfExistsAsync`, `DropExtensionIfExistsAsync` | Drops it. PostgreSQL refuses while something uses it. |

```csharp
await pg.CreateEnumIfNotExistsAsync<OrderStatus>();
await pg.CreateEnumIfNotExistsAsync("app", "priority", ["Low", "High"]);
await pg.CreateDomainIfNotExistsAsync("app", "email", "text", "VALUE LIKE '%@%'");
await pg.CreateExtensionIfNotExistsAsync("citext");
```

The first line needs [`[DmPostgreSqlEnum]`](../data-annotations#enums-on-postgresql) on the .NET enum.

The get methods return these models:

| Model | Properties |
|-------|------------|
| `DmPostgreSqlEnum` | `SchemaName`, `Name`, `Values`, `HasCasts`, and `NumberType`: the type of the numbers that the cast accepts |
| `DmPostgreSqlDomain` | `SchemaName`, `Name`, `DataType`, `Check`, `DefaultExpression`, `IsNullable`, `Collation` |
| `DmPostgreSqlExtension` | `SchemaName`, `Name`, `Version` |

`AlterEnumIfExistsAsync` and `AlterDomainIfExistsAsync` throw when PostgreSQL cannot make the change, such as removing a value. You cannot use a new value of an enum until the transaction that added it is committed.

## Grants

| Method | What it does |
|--------|--------------|
| `DoesGrantExistAsync` | Checks whether a role has all the permissions that you name. |
| `GetGrantAsync` | Gets the permissions of one role on a table, or `null`. |
| `GetGrantsAsync` | Gets the permissions of every role on a table. |
| `GrantAsync` | Gives a role permissions. |
| `RevokeAsync` | Takes permissions away. |
| `RevokeAllInSchemaAsync` | Takes away every permission that a role has in a schema. |

```csharp
await pg.GrantAsync<Project>("app", DmPostgreSqlTablePrivileges.ReadWrite);
await pg.RevokeAsync<Project>("app", DmPostgreSqlTablePrivileges.Delete);
```

The get methods return a `DmPostgreSqlGrant` with the `Role` and its `Privileges`. They show only the permissions that the role was given itself. They do not show permissions that it has through another role.

## Roles

| Method | What it does |
|--------|--------------|
| `DoesRoleExistAsync` | Checks whether a role exists. |
| `GetRoleAsync` | Gets one role, or `null`. |
| `GetRolesAsync` | Gets all roles, except the ones that PostgreSQL has itself. |
| `GetRoleNamesAsync` | Gets their names. |
| `CreateRoleIfNotExistsAsync` | Creates a role. |
| `AlterRoleIfExistsAsync` | Changes a role. |
| `RenameRoleIfExistsAsync` | Renames a role. |
| `DropRoleIfExistsAsync` | Drops a role. |
| `DoesRoleMemberExistAsync` | Checks whether a role is a member of another role. |
| `GetRoleMemberNamesAsync` | Gets the names of the members. |
| `AddRoleMemberIfNotExistsAsync` | Adds a member, which gets the permissions of the role. |
| `RemoveRoleMemberIfExistsAsync` | Removes a member. |

```csharp
await pg.CreateRoleIfNotExistsAsync("app", canLogin: true, password: password);
await pg.AlterRoleIfExistsAsync(new DmPostgreSqlRole("app", canLogin: true)); // keeps the password
await pg.AddRoleMemberIfNotExistsAsync("readers", "app");
```

Note the following:

- **A `DmPostgreSqlRole` has the properties `Name`, `CanLogin`, `BypassesRowSecurity` and `IsSuperuser`.** `Password` is always `null` when you read a role.
- **Every database on the server has the same roles.** A change here affects all of them.
- **Role names are exact.** `App` and `app` are different roles.
- **Your connection needs permission to manage roles.** This is `CREATEROLE`, or a superuser.
- **A password cannot have control characters or invisible characters.** PostgreSQL clients do not all read them the same way.
- **DapperMatic sends only the hash of a password.** The password is therefore not in the server log.
- **PostgreSQL refuses to drop a role that still has permissions, owns something, or is in a policy.** Call `RevokeAllInSchemaAsync` for each schema first. If the role owns tables or is named in a policy, change those too.

## Session value functions

A session value function returns a value that you set with [DmSession](../row-level-security#setting-the-values). Policies compare rows with it.

| Method | What it does |
|--------|--------------|
| `DoesSessionValueFunctionExistAsync` | Checks whether a function exists. |
| `GetSessionValueFunctionAsync` | Gets one function, or `null`. |
| `GetSessionValueFunctionsAsync` | Gets the functions in a schema. |
| `GetSessionValueFunctionNamesAsync` | Gets their names. |
| `CreateSessionValueFunctionIfNotExistsAsync` | Creates a function. |
| `RenameSessionValueFunctionIfExistsAsync` | Renames a function. Policies that use it still work. |
| `DropSessionValueFunctionIfExistsAsync` | Drops a function. PostgreSQL refuses if a policy uses it. |

```csharp
await pg.CreateSessionValueFunctionIfNotExistsAsync(null, "current_org_id", "app.organization_id", typeof(Guid));
```

A `DmPostgreSqlSessionValueFunction` has the properties `SchemaName`, `FunctionName`, `SessionValueName` and `SqlType`.

These methods see only functions that do nothing except return one session value, in the way that DapperMatic writes them. They never rename or drop your other functions. If another function already has the name, the create method leaves it alone and returns `false`.

## Security-invoker views

A normal view uses the permissions of its owner, so it can show rows that a policy hides. A security-invoker view uses the permissions and policies of the role that queries it. This needs PostgreSQL 15 or later.

| Method | What it does |
|--------|--------------|
| `CreateSecurityInvokerViewIfNotExistsAsync` | Creates a security-invoker view. |
| `IsSecurityInvokerViewAsync` | Checks whether a view is one. |
| `SetSecurityInvokerIfViewExistsAsync` | Changes a view to a security-invoker view, or back. |

```csharp
await pg.CreateSecurityInvokerViewIfNotExistsAsync(null, "open_projects", "SELECT id FROM projects WHERE is_open");
```

For everything else, use the normal [view methods](./view-methods). When you update or rename a security-invoker view, it stays one, and it keeps its permissions. `DmView` does not record whether a view is a security-invoker view, so use `CreateSecurityInvokerViewIfNotExistsAsync` to copy one.
