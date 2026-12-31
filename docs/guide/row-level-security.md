# Row-Level Security

With row-level security, the database decides which rows each query can read or write. If you forget a `WHERE organization_id = ...` clause, the query still cannot return another organization's rows. This protection applies to every query on the connection, from any library.

Row-level security has two parts:

1. **Your application identifies the current user or organization.** It sets values on each connection with [`DmSession.SetAsync`](./errors-and-sessions#session-values-for-row-level-security).
2. **Policies in the database** compare each row with those values.

You can put the policies on your models, and the [migrator](./migrations) creates and updates them. You can also write them in SQL and run them yourself. The examples on this page show both ways. Copy them and change them.

| Database | Support |
|----------|---------|
| [PostgreSQL](#postgresql) | Policies per table and per command |
| [SQL Server](#sql-server) | One policy per table, with filter and block conditions |
| [MySQL and MariaDB](#mysql-and-mariadb) | No built-in support. Use filtered views instead |
| SQLite | No support |

The examples use the names `app.organization_id` and `organization_id`. You can use any names, such as `app.tenant_id` and `tenant_id`.

## Setting the Values

Set the values each time you open a connection, before you run a query:

```csharp
using MJCZone.DapperMatic.Security;

await using var connection = new NpgsqlConnection(connectionString);
await connection.OpenAsync();

await DmSession.SetAsync(connection, new Dictionary<string, object?>
{
    ["app.organization_id"] = organizationId, // a Guid
    ["app.user_id"] = userId,
});
```

Open all connections in one place in your code, so that you always set the values. If you do not set them, the policies on this page return no organization's rows.

PostgreSQL requires a dot in each name. SQL Server accepts the same names. On MySQL and MariaDB, use the name of the variable that [your function reads](#mysql-and-mariadb).

`DmSession` writes a date in ISO format, such as `2026-12-28T13:04:05`. A UTC date ends with `Z`, which older versions of MySQL cannot read. A value with parts of a second can have seven digits, so on SQL Server read it as `datetime2` and not as `datetime`.

## PostgreSQL

### Setting up

Policies do not apply to superusers, to roles with `BYPASSRLS`, or to the owner of the table. Therefore, use one role to create and migrate the tables, and a different role for your application:

::: code-group

```csharp [DapperMatic]
var pg = db.PostgreSql();
await pg.CreateRoleIfNotExistsAsync("app", canLogin: true);           // the application
await pg.CreateRoleIfNotExistsAsync("catalog_admin", canLogin: true); // changes the global data
await pg.CreateRoleIfNotExistsAsync("service", canLogin: true);       // background jobs
```

```sql [SQL]
CREATE ROLE app LOGIN;           -- the application
CREATE ROLE catalog_admin LOGIN; -- changes the global data
CREATE ROLE service LOGIN;       -- background jobs
```

:::

To set a password too, add `password:`.

Create functions that read the session values. This keeps the policies short. The first argument in the C# code is the schema, and `null` means `public`:

::: code-group

```csharp [DapperMatic]
await pg.CreateSessionValueFunctionIfNotExistsAsync(null, "current_org_id", "app.organization_id", typeof(Guid));
await pg.CreateSessionValueFunctionIfNotExistsAsync(null, "current_user_id", "app.user_id", typeof(Guid));
```

```sql [SQL]
CREATE FUNCTION current_org_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.organization_id', true), '')::uuid $$;

CREATE FUNCTION current_user_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.user_id', true), '')::uuid $$;
```

:::

::: warning Always use NULLIF
A new connection returns `NULL` for a value that you have not set. A reused connection from the pool returns an empty string instead, and `''::uuid` causes an error. Without `NULLIF`, a policy can work at first and later fail with `invalid input syntax for type uuid: ""`. With `NULLIF`, the value is `NULL` and the policy matches no rows.
:::

DapperMatic always adds `NULLIF`.

Then turn on row-level security for each table, and give the application role the permissions that it needs:

::: code-group

```csharp [DapperMatic]
await pg.SetRowSecurityAsync<Project>(isEnabled: true);
await pg.GrantAsync<Project>("app", DmPostgreSqlTablePrivileges.ReadWrite);
```

```sql [SQL]
ALTER TABLE projects ENABLE ROW LEVEL SECURITY;
GRANT SELECT, INSERT, UPDATE, DELETE ON projects TO app;
```

:::

If a table has row-level security but no policy, queries return no rows. If a table does not have row-level security, queries return every row. **Remember to turn it on for each new table.** If you put a policy on the model, DapperMatic does it for you. If you later drop the last policy, row-level security stays on, and the table shows no rows.

A policy has two conditions:

- `USING` decides which existing rows a command can see.
- `WITH CHECK` decides which new or changed rows a command can write.

### Policies on your models

You can declare policies with attributes. The [migrator](./migrations) then creates them, so you do not write the SQL. Each example below shows both ways:

```csharp
[DmTable(tableName: "projects")]
[DmPostgreSqlPolicy("org_member",
    Using = "organization_id = current_org_id()",
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlGrant("app", DmPostgreSqlTablePrivileges.ReadWrite)]
public class Project
{
    [DmColumn("id", isPrimaryKey: true)]
    public Guid Id { get; set; }

    [DmColumn("organization_id")]
    public Guid OrganizationId { get; set; }
}
```

A policy also turns on row-level security for the table, so you cannot forget it.

The policy calls the function `current_org_id()`. Create it in a [hook](./migrations#dropping-and-creating-a-view-around-a-run) that runs before the changes:

```csharp
var migrator = new DmMigrator()
    .AddTable<Project>()
    .BeforeChanges(async context =>
    {
        await context.Connection.PostgreSql().CreateSessionValueFunctionIfNotExistsAsync(
            null, "current_org_id", "app.organization_id", typeof(Guid), context.Transaction);
    });
```

| Attribute | What it does |
|-----------|--------------|
| `[DmPostgreSqlPolicy(name)]` | Creates a policy. Set `Using`, `WithCheck`, `Command`, `Roles`, `IsRestrictive` and `PreviousNames`. |
| `[DmPostgreSqlGrant(role, privileges)]` | Gives a role permissions on the table. The role can also use the schema, and the sequences of `serial` columns if it can insert rows. |
| `[DmPostgreSqlRowSecurity]` | Turns on row-level security without a policy. With `Force = true`, the policies also apply to the owner of the table. |
| `[DmPostgreSqlDroppedPolicies(names)]` | Drops policies that the table no longer has. |

Note the following:

- **Conditions are SQL.** Use the names of columns, not of properties.
- **Use `{schema}` to name another table in the same schema**, such as `EXISTS (SELECT 1 FROM {schema}.orders o WHERE ...)`. DapperMatic replaces it with the schema of the table. You need this if you have [one schema per tenant](./migrations#using-one-schema-per-tenant).
- **Role names are exact.** Uppercase and lowercase letters are different. The attributes do not create roles, so create them first, for example in the same hook.
- **The other databases ignore these attributes.** Each database has its own attributes, and one model can have all of them. If a model has none for your database, nothing protects its rows. After a run, `table.Reconciliation.IgnoredProviderElements` lists what was ignored. The log message for the table names it too. To leave it out of the messages, set `LogIgnoredProviderElements` to `false` in the [migrator options](./migrations.md#options).

See [With Migrations](#with-migrations) for what the migrator does when a policy changes.

### Organization member: read and write

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "projects")]
[DmPostgreSqlPolicy("org_member",
    Using = "organization_id = current_org_id()",
    WithCheck = "organization_id = current_org_id()")]
public class Project { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_member ON projects FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());
```

:::

`WITH CHECK` also prevents a user from moving a row to another organization.

### Append only

Use this for audit logs and events. There is no policy for `UPDATE` or `DELETE`, so those commands find no rows:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "audit_events")]
[DmPostgreSqlPolicy("org_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("org_append", Command = DmPostgreSqlPolicyCommand.Insert,
    WithCheck = "organization_id = current_org_id()")]
public class AuditEvent { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_read ON audit_events FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY org_append ON audit_events FOR INSERT
  WITH CHECK (organization_id = current_org_id());
```

:::

`INSERT ... RETURNING` needs both policies.

### Read only

Use this for rows that another role writes, such as invoices:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "invoices")]
[DmPostgreSqlPolicy("org_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id()")]
public class Invoice { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_read ON invoices FOR SELECT
  USING (organization_id = current_org_id());
```

:::

### Organization rows plus global rows

Global rows have no organization. Everyone can read them, but each organization can write only its own rows:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "templates")]
[DmPostgreSqlPolicy("org_or_global_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id() OR organization_id IS NULL")]
[DmPostgreSqlPolicy("org_insert", Command = DmPostgreSqlPolicyCommand.Insert,
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("org_update", Command = DmPostgreSqlPolicyCommand.Update,
    Using = "organization_id = current_org_id()",
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("org_delete", Command = DmPostgreSqlPolicyCommand.Delete,
    Using = "organization_id = current_org_id()")]
public class Template { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_or_global_read ON templates FOR SELECT
  USING (organization_id = current_org_id() OR organization_id IS NULL);

CREATE POLICY org_insert ON templates FOR INSERT
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY org_update ON templates FOR UPDATE
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY org_delete ON templates FOR DELETE
  USING (organization_id = current_org_id());
```

:::

### Global catalog

Everyone can read the rows. Only the `catalog_admin` role can write them:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "countries")]
[DmPostgreSqlPolicy("catalog_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "true")]
[DmPostgreSqlPolicy("catalog_write", Roles = ["catalog_admin"],
    Using = "true",
    WithCheck = "true")]
public class Country { /* ... */ }
```

```sql [SQL]
CREATE POLICY catalog_read ON countries FOR SELECT
  USING (true);

CREATE POLICY catalog_write ON countries FOR ALL TO catalog_admin
  USING (true)
  WITH CHECK (true);
```

:::

### A user's own rows

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "user_settings")]
[DmPostgreSqlPolicy("own_rows",
    Using = "user_id = current_user_id()",
    WithCheck = "user_id = current_user_id()")]
public class UserSetting { /* ... */ }
```

```sql [SQL]
CREATE POLICY own_rows ON user_settings FOR ALL
  USING (user_id = current_user_id())
  WITH CHECK (user_id = current_user_id());
```

:::

### A user's own rows within the organization

Put both conditions in one policy. PostgreSQL combines separate policies with `OR`, so two policies would show every row of the organization:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "drafts")]
[DmPostgreSqlPolicy("own_rows_in_org",
    Using = "organization_id = current_org_id() AND user_id = current_user_id()",
    WithCheck = "organization_id = current_org_id() AND user_id = current_user_id()")]
public class Draft { /* ... */ }
```

```sql [SQL]
CREATE POLICY own_rows_in_org ON drafts FOR ALL
  USING (organization_id = current_org_id() AND user_id = current_user_id())
  WITH CHECK (organization_id = current_org_id() AND user_id = current_user_id());
```

:::

### Everyone in the organization reads, the author writes

PostgreSQL combines these two policies with `OR`:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "comments")]
[DmPostgreSqlPolicy("org_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("author_write",
    Using = "organization_id = current_org_id() AND user_id = current_user_id()",
    WithCheck = "organization_id = current_org_id() AND user_id = current_user_id()")]
public class Comment { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_read ON comments FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY author_write ON comments FOR ALL
  USING (organization_id = current_org_id() AND user_id = current_user_id())
  WITH CHECK (organization_id = current_org_id() AND user_id = current_user_id());
```

:::

### Service or internal tables

Only the `service` role can see these rows:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "job_queue")]
[DmPostgreSqlPolicy("service_only", Roles = ["service"],
    Using = "true",
    WithCheck = "true")]
public class QueuedJob { /* ... */ }
```

```sql [SQL]
CREATE POLICY service_only ON job_queue FOR ALL TO service
  USING (true)
  WITH CHECK (true);
```

:::

You can also add this policy to a table that has other policies. Background jobs can then use the rows of every organization.

### Reports across organizations

The `reporting` role can read every row but cannot write. Add these attributes to the ones that the model already has:

::: code-group

```csharp [DapperMatic]
await db.PostgreSql().CreateRoleIfNotExistsAsync("reporting", canLogin: true);
```

```sql [SQL]
CREATE ROLE reporting LOGIN;
```

:::

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "projects")]
[DmPostgreSqlPolicy("reporting_read", Command = DmPostgreSqlPolicyCommand.Select, Roles = ["reporting"],
    Using = "true")]
[DmPostgreSqlGrant("reporting", DmPostgreSqlTablePrivileges.Select)]
public class Project { /* ... */ }
```

```sql [SQL]
GRANT SELECT ON projects TO reporting;

CREATE POLICY reporting_read ON projects FOR SELECT TO reporting
  USING (true);
```

:::

### Several organizations at once

Use this when a parent organization can see its child organizations, or when a user belongs to several organizations. `DmSession` joins the items of a list with commas:

```csharp
await DmSession.SetAsync(connection, new Dictionary<string, object?>
{
    ["app.organization_ids"] = new[] { parentId, childId, otherChildId },
});
```

::: code-group

```csharp [DapperMatic]
// Once, for example in a BeforeChanges hook
await db.PostgreSql().CreateSessionValueFunctionIfNotExistsAsync(
    null, "current_org_ids", "app.organization_ids", typeof(Guid[]));
```

```sql [SQL]
CREATE FUNCTION current_org_ids() RETURNS uuid[] LANGUAGE sql STABLE AS
$$ SELECT string_to_array(NULLIF(current_setting('app.organization_ids', true), ''), ',')::uuid[] $$;
```

:::

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "sites")]
[DmPostgreSqlPolicy("any_of_my_orgs",
    Using = "organization_id = ANY (current_org_ids())",
    WithCheck = "organization_id = ANY (current_org_ids())")]
public class Site { /* ... */ }
```

```sql [SQL]
CREATE POLICY any_of_my_orgs ON sites FOR ALL
  USING (organization_id = ANY (current_org_ids()))
  WITH CHECK (organization_id = ANY (current_org_ids()));
```

:::

### A child table without the column

The table `order_lines` has no `organization_id` column, but `orders` does. The policy on `orders` also applies inside the subquery:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "orders")]
[DmPostgreSqlPolicy("org_member",
    Using = "organization_id = current_org_id()",
    WithCheck = "organization_id = current_org_id()")]
public class Order { /* ... */ }

[DmTable(tableName: "order_lines")]
[DmPostgreSqlPolicy("through_order",
    Using = "EXISTS (SELECT 1 FROM {schema}.orders o WHERE o.id = order_lines.order_id)",
    WithCheck = "EXISTS (SELECT 1 FROM {schema}.orders o WHERE o.id = order_lines.order_id)")]
public class OrderLine { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_member ON orders FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY through_order ON order_lines FOR ALL
  USING (EXISTS (SELECT 1 FROM orders o WHERE o.id = order_lines.order_id))
  WITH CHECK (EXISTS (SELECT 1 FROM orders o WHERE o.id = order_lines.order_id));
```

:::

It is usually faster and simpler to add `organization_id` to the child table.

### Roles from a membership table

Every member can read the documents. Only an admin of the organization can delete them:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "memberships")]
[DmPostgreSqlPolicy("own_memberships", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "user_id = current_user_id()")]
public class Membership { /* ... */ }

[DmTable(tableName: "documents")]
[DmPostgreSqlPolicy("org_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("admin_delete", Command = DmPostgreSqlPolicyCommand.Delete,
    Using = """
        organization_id = current_org_id()
        AND EXISTS (
          SELECT 1 FROM {schema}.memberships m
          WHERE m.organization_id = documents.organization_id
            AND m.user_id = current_user_id()
            AND m.role = 'admin'
        )
        """)]
public class Document { /* ... */ }
```

```sql [SQL]
CREATE POLICY own_memberships ON memberships FOR SELECT
  USING (user_id = current_user_id());

CREATE POLICY org_read ON documents FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY admin_delete ON documents FOR DELETE
  USING (
    organization_id = current_org_id()
    AND EXISTS (
      SELECT 1 FROM memberships m
      WHERE m.organization_id = documents.organization_id
        AND m.user_id = current_user_id()
        AND m.role = 'admin'
    )
  );
```

:::

Note two things about this example:

- Write `documents.organization_id` in full. Inside the subquery, `organization_id` alone means the column in `memberships`.
- Do not query `memberships` in its own policy. PostgreSQL then fails with "infinite recursion detected".

### Published rows

Everyone can read published rows. An organization can also read its own unpublished rows:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "articles")]
[DmPostgreSqlPolicy("published_or_own", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "is_published OR organization_id = current_org_id()")]
public class Article { /* ... */ }
```

```sql [SQL]
CREATE POLICY published_or_own ON articles FOR SELECT
  USING (is_published OR organization_id = current_org_id());
```

:::

### Rows that become read-only

Users can change, post or delete an open entry. After they post it, they can only read it:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "ledger_entries")]
[DmPostgreSqlPolicy("org_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("org_insert", Command = DmPostgreSqlPolicyCommand.Insert,
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("open_update", Command = DmPostgreSqlPolicyCommand.Update,
    Using = "organization_id = current_org_id() AND NOT is_posted",
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("open_delete", Command = DmPostgreSqlPolicyCommand.Delete,
    Using = "organization_id = current_org_id() AND NOT is_posted")]
public class LedgerEntry { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_read ON ledger_entries FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY org_insert ON ledger_entries FOR INSERT
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY open_update ON ledger_entries FOR UPDATE
  USING (organization_id = current_org_id() AND NOT is_posted)
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY open_delete ON ledger_entries FOR DELETE
  USING (organization_id = current_org_id() AND NOT is_posted);
```

:::

### A limit that applies to all policies

PostgreSQL combines ordinary policies with `OR`, so each new policy can only give more access. It combines a `RESTRICTIVE` policy with `AND`, so the condition always applies. A restrictive policy gives no access itself, so the table also needs an ordinary policy:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "contracts")]
[DmPostgreSqlPolicy("org_boundary", Roles = ["app"], IsRestrictive = true,
    Using = "organization_id = current_org_id()",
    WithCheck = "organization_id = current_org_id()")]
[DmPostgreSqlPolicy("owner_access",
    Using = "user_id = current_user_id()",
    WithCheck = "user_id = current_user_id()")]
[DmPostgreSqlPolicy("shared_read", Command = DmPostgreSqlPolicyCommand.Select,
    Using = "is_shared")]
public class Contract { /* ... */ }
```

```sql [SQL]
CREATE POLICY org_boundary ON contracts AS RESTRICTIVE FOR ALL TO app
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY owner_access ON contracts FOR ALL
  USING (user_id = current_user_id())
  WITH CHECK (user_id = current_user_id());

CREATE POLICY shared_read ON contracts FOR SELECT
  USING (is_shared);
```

:::

In this example, users can see a shared contract only if it belongs to their organization.

### Things to watch for on PostgreSQL

::: danger PgBouncer in transaction mode
Do not use `DmSession` with PgBouncer in transaction or statement mode, or with a hosted pooler that works in the same way. The pooler shares one database connection between clients. Another client could read your organization's rows, and your own query could run without its values.

Connect directly or use session mode. If you cannot, set the values at the start of every transaction, for that transaction only:

```csharp
await using var tx = await connection.BeginTransactionAsync();
await connection.ExecuteAsync(
    "SELECT set_config('app.organization_id', @id, true)", // true: only for this transaction
    new { id = organizationId.ToString() },
    tx
);
```
:::

- **PostgreSQL does not always report a refused change.** An `INSERT` that the policy does not allow fails with an error. So does an `UPDATE` that moves a row out of reach. An `UPDATE` or `DELETE` of a hidden row changes 0 rows and reports no error. If you want an error, do not give the role that permission. For example, grant only `DmPostgreSqlTablePrivileges.Select | DmPostgreSqlTablePrivileges.Insert` (in SQL, `GRANT SELECT, INSERT ON audit_events TO app`).
- **Any SQL on the connection can change the values.** This includes injected SQL. Do not use a setting such as `app.is_admin` to give admin access. Use a separate role, and always pass values to queries as parameters.
- **Policies do not apply to the owner of a table.** If your application owns its tables, run `ALTER TABLE projects FORCE ROW LEVEL SECURITY`, or put `[DmPostgreSqlRowSecurity(Force = true)]` on the model. Your migration hooks then also see only the rows that the policies allow. Policies never apply to a superuser.
- **A view uses the permissions of its owner.** If the policies do not apply to the owner, the view returns every row. On PostgreSQL 15 and later, create views `WITH (security_invoker = true)`, or call `db.PostgreSql().CreateSecurityInvokerViewIfNotExistsAsync(schemaName, viewName, definition)`.
- **On a partitioned table, the policies apply only to queries on the parent table.** A query on a partition uses the policies of that partition. Do not give the application role permissions on the partitions.
- **`TRUNCATE` ignores policies.** Do not give this permission to the application role.
- **Foreign keys and unique constraints check every row.** A row can therefore reference another organization's row. To prevent this, include the organization in the key: `FOREIGN KEY (organization_id, project_id) REFERENCES projects (organization_id, id)`.
- **Do not count on an index on an enum or `citext` column.** PostgreSQL does not use it for a user that a policy applies to. An index on a number or `text` column works.
- **Add an index on the column that the policy compares**, which is usually `organization_id`. Every query now filters on it.

## SQL Server

A SQL Server policy can have two kinds of condition:

- A **filter** hides rows from every command.
- A **block** refuses a write with an error.

::: warning A filter does not check new rows
With only a filter, a user can insert a row for another organization, or move a row there. Always add a block condition, unless the user cannot write to the table.
:::

### Setting up on SQL Server

Policies apply to everyone, also to `dbo` and `sysadmin`. Create a login and a user for your application, and a role that gets the permissions:

::: code-group

```csharp [DapperMatic]
var ms = db.SqlServer();
await ms.CreateLoginIfNotExistsAsync("app_login", password);       // the account on the server
await ms.CreateUserIfNotExistsAsync("app_user", "app_login");      // its user in this database
await ms.CreateRoleIfNotExistsAsync("app");
await ms.AddRoleMemberIfNotExistsAsync("app", "app_user");
```

```sql [SQL]
CREATE LOGIN app_login WITH PASSWORD = '...'; -- the account on the server
CREATE USER app_user FOR LOGIN app_login;     -- its user in this database
CREATE ROLE app;
ALTER ROLE app ADD MEMBER app_user;
```

:::

Then put the policy and the permissions on the model:

```csharp
[DmTable(tableName: "projects")]
[DmSqlServerPolicy(
    Filter = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)",
    Block = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)")]
[DmSqlServerGrant("app", DmSqlServerTablePrivileges.ReadWrite)]
public class Project { /* ... */ }
```

| Attribute | What it does |
|-----------|--------------|
| `[DmSqlServerPolicy]` | Creates a policy. A table can have one. |
| `[DmSqlServerGrant(role, privileges)]` | Gives a role or user permissions on the table. |
| `[DmSqlServerDroppedPolicies(names)]` | Drops policies that the table no longer has. |

`[DmSqlServerPolicy]` has these conditions. Set only the ones that you need:

| Property | The condition that |
|----------|--------------------|
| `Filter` | a row must meet to be visible |
| `Block` | a row must meet for any write, before and after it |
| `BlockInsert` | a new row must meet |
| `BlockUpdate` | a changed row must meet, with its new values |
| `BlockUpdateBefore` | a row must meet to be changed, with its old values |
| `BlockDelete` | a row must meet to be deleted |

Use `Block` alone, or the four others in any combination. You can also set `IsEnabled` and `PreviousNames`.

Note the following:

- **Conditions are SQL.** Use the names of columns, not of properties. `{schema}` stands for the schema of the table.
- **DapperMatic writes the functions.** SQL Server needs an inline function for each condition. DapperMatic creates them, and gives them the columns that the condition uses.
- **The policy and its functions are in the schema of the table.** Without a name, the policy is called `projects_policy`, after the table. The functions are called `projects_policy_filter`, `projects_policy_block`, and so on.
- **In a subquery, give each table an alias.** Write a column of the table itself in full, such as `order_lines.order_id`.

To keep the attributes short, put a condition that you use often in a constant:

```csharp
public static class Rls
{
    public const string OwnOrg = "organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier)";
    public const string OwnUser = "user_id = CAST(SESSION_CONTEXT(N'app.user_id') AS uniqueidentifier)";
    public const string Never = "1 = 0";
}
```

### Examples for SQL Server

These policies cover the same cases as the PostgreSQL examples:

::: code-group

```csharp [DapperMatic]
// Organization member: read and write
[DmTable(tableName: "projects")]
[DmSqlServerPolicy(Filter = Rls.OwnOrg, Block = Rls.OwnOrg)]
public class Project { /* ... */ }

// Append only
[DmTable(tableName: "audit_events")]
[DmSqlServerPolicy(Filter = Rls.OwnOrg, BlockInsert = Rls.OwnOrg, BlockUpdateBefore = Rls.Never, BlockDelete = Rls.Never)]
public class AuditEvent { /* ... */ }

// Read only
[DmTable(tableName: "invoices")]
[DmSqlServerPolicy(Filter = Rls.OwnOrg, Block = Rls.Never)]
public class Invoice { /* ... */ }

// Organization rows plus global rows: reads both, writes its own
[DmTable(tableName: "templates")]
[DmSqlServerPolicy(Filter = Rls.OwnOrg + " OR organization_id IS NULL", Block = Rls.OwnOrg)]
public class Template { /* ... */ }

// Global catalog: everyone reads, members of the catalog_admin role write
[DmTable(tableName: "countries")]
[DmSqlServerPolicy(Block = "IS_ROLEMEMBER(N'catalog_admin') = 1")]
public class Country { /* ... */ }

// A user's own rows
[DmTable(tableName: "user_settings")]
[DmSqlServerPolicy(Filter = Rls.OwnUser, Block = Rls.OwnUser)]
public class UserSetting { /* ... */ }

// Service or internal tables
[DmTable(tableName: "job_queue")]
[DmSqlServerPolicy(Filter = "IS_ROLEMEMBER(N'service') = 1", Block = "IS_ROLEMEMBER(N'service') = 1")]
public class QueuedJob { /* ... */ }

// Several organizations at once
[DmTable(tableName: "sites")]
[DmSqlServerPolicy(Filter = AnyOfMyOrgs, Block = AnyOfMyOrgs)]
public class Site
{
    private const string AnyOfMyOrgs = """
        EXISTS (
          SELECT 1
          FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'app.organization_ids') AS nvarchar(4000)), N',') AS ids
          WHERE organization_id = CAST(ids.value AS uniqueidentifier)
        )
        """;
}

// A child table without the column
[DmTable(tableName: "order_lines")]
[DmSqlServerPolicy(Filter = ThroughOrder, Block = ThroughOrder)]
public class OrderLine
{
    private const string ThroughOrder =
        "EXISTS (SELECT 1 FROM {schema}.orders AS o WHERE o.id = order_lines.order_id AND o." + Rls.OwnOrg + ")";
}
```

```sql [SQL]
CREATE SCHEMA rls;
GO
CREATE FUNCTION rls.own_org(@organization_id uniqueidentifier)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed
  WHERE @organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier);
GO
CREATE FUNCTION rls.own_org_or_global(@organization_id uniqueidentifier)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed
  WHERE @organization_id IS NULL
     OR @organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier);
GO
CREATE FUNCTION rls.own_user(@user_id uniqueidentifier)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed
  WHERE @user_id = CAST(SESSION_CONTEXT(N'app.user_id') AS uniqueidentifier);
GO
CREATE FUNCTION rls.any_of_my_orgs(@organization_id uniqueidentifier)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed
  FROM STRING_SPLIT(CAST(SESSION_CONTEXT(N'app.organization_ids') AS nvarchar(4000)), N',') AS ids
  WHERE @organization_id = CAST(ids.value AS uniqueidentifier);
GO
CREATE FUNCTION rls.in_role(@role sysname)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed WHERE IS_ROLEMEMBER(@role) = 1;
GO
CREATE FUNCTION rls.never()
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed WHERE 1 = 0;
GO

-- Organization member: read and write
CREATE SECURITY POLICY rls.projects_policy
  ADD FILTER PREDICATE rls.own_org(organization_id) ON dbo.projects,
  ADD BLOCK PREDICATE rls.own_org(organization_id) ON dbo.projects;

-- Append only
CREATE SECURITY POLICY rls.audit_events_policy
  ADD FILTER PREDICATE rls.own_org(organization_id) ON dbo.audit_events,
  ADD BLOCK PREDICATE rls.own_org(organization_id) ON dbo.audit_events AFTER INSERT,
  ADD BLOCK PREDICATE rls.never() ON dbo.audit_events BEFORE UPDATE,
  ADD BLOCK PREDICATE rls.never() ON dbo.audit_events BEFORE DELETE;

-- Read only
CREATE SECURITY POLICY rls.invoices_policy
  ADD FILTER PREDICATE rls.own_org(organization_id) ON dbo.invoices,
  ADD BLOCK PREDICATE rls.never() ON dbo.invoices;

-- Organization rows plus global rows: reads both, writes its own
CREATE SECURITY POLICY rls.templates_policy
  ADD FILTER PREDICATE rls.own_org_or_global(organization_id) ON dbo.templates,
  ADD BLOCK PREDICATE rls.own_org(organization_id) ON dbo.templates;

-- Global catalog: everyone reads, members of the catalog_admin role write
CREATE SECURITY POLICY rls.countries_policy
  ADD BLOCK PREDICATE rls.in_role(N'catalog_admin') ON dbo.countries;

-- A user's own rows
CREATE SECURITY POLICY rls.user_settings_policy
  ADD FILTER PREDICATE rls.own_user(user_id) ON dbo.user_settings,
  ADD BLOCK PREDICATE rls.own_user(user_id) ON dbo.user_settings;

-- Service or internal tables
CREATE SECURITY POLICY rls.job_queue_policy
  ADD FILTER PREDICATE rls.in_role(N'service') ON dbo.job_queue,
  ADD BLOCK PREDICATE rls.in_role(N'service') ON dbo.job_queue;

-- Several organizations at once
CREATE SECURITY POLICY rls.sites_policy
  ADD FILTER PREDICATE rls.any_of_my_orgs(organization_id) ON dbo.sites,
  ADD BLOCK PREDICATE rls.any_of_my_orgs(organization_id) ON dbo.sites;

-- A child table without the column
GO
CREATE FUNCTION rls.own_order(@order_id uniqueidentifier)
RETURNS TABLE WITH SCHEMABINDING AS RETURN
  SELECT 1 AS allowed
  FROM dbo.orders AS o
  WHERE o.id = @order_id
    AND o.organization_id = CAST(SESSION_CONTEXT(N'app.organization_id') AS uniqueidentifier);
GO
CREATE SECURITY POLICY rls.order_lines_policy
  ADD FILTER PREDICATE rls.own_order(order_id) ON dbo.order_lines,
  ADD BLOCK PREDICATE rls.own_order(order_id) ON dbo.order_lines;
```

:::

`GO` works only in tools such as SSMS and `sqlcmd`. If you run this script from code, run each part as a separate command.

### Things to watch for on SQL Server

- **A table can have only one policy that is on.** Put every condition that makes a row visible in one filter. If the table already has another policy, the migrator stops with an error that names it.
- **You cannot create a policy for one role.** Check the role in the condition instead, with `IS_ROLEMEMBER`.
- **Policies also apply to administrators.** An administrator who corrects data sees no rows. To allow it, add `OR IS_ROLEMEMBER(N'db_owner') = 1` to the condition. You can also turn off the policy for a moment with `SetPolicyEnabledIfExistsAsync`, but then everyone sees every row.
- **Your migration hooks see only the rows that the policies allow**, unless the condition allows the account of the migrator.
- **You can set each value only once per connection.** `DmSession` makes the values read-only, so injected SQL cannot change them. You can set them again after the connection returns to the pool.
- **A value can contain up to 4,000 characters.** This is enough for about 100 GUIDs.
- **A denied permission counts for more than a granted one.** The migrator does not remove a denial that someone made. It reports it as [drift](./extension-methods/reconciliation-methods#drift).

SQL Server refuses to change a table that a policy uses. For a policy on your models, the migrator drops the policy, makes the change, and creates the policy again, in one transaction. Another policy blocks the change. See [Views, triggers, functions and procedures](./migrations#views-triggers-functions-and-procedures).

For all methods, see [SQL Server Methods](./extension-methods/sql-server-methods).

## MySQL and MariaDB

MySQL and MariaDB do not have row-level security. Instead, use a filtered view: a view that shows only the rows that match the session value. Give the application access to the view, but not to the table.

### Setting up on MySQL and MariaDB

Create a user for your application, and a function that reads the session value. The function is necessary because a view cannot read a variable directly:

::: code-group

```csharp [DapperMatic]
var my = db.MySql(); // MariaDB too
await my.CreateUserIfNotExistsAsync("app", password);
await my.CreateSessionValueFunctionIfNotExistsAsync(null, "current_org_id", "organization_id", typeof(Guid));
```

```sql [SQL]
CREATE USER app IDENTIFIED BY '...';

CREATE FUNCTION current_org_id() RETURNS char(36) DETERMINISTIC NO SQL
  RETURN @organization_id;
```

:::

MySQL normally lets only an administrator create a function. This is because the binary log is on by default. Use an account with the `SUPER` privilege, or let an administrator set `log_bin_trust_function_creators` to `1`. MySQL 5.7 and MariaDB turn the binary log off by default.

The function above reads the variable `@organization_id`, so set the value with that name:

```csharp
await DmSession.SetAsync(connection, new Dictionary<string, object?> { ["organization_id"] = organizationId });
```

Add `AllowUserVariables=True` to the connection string. With the MySql.Data driver, also add `ConnectionReset=True`. See [Errors and Sessions](./errors-and-sessions#session-values-for-row-level-security).

### Filtered views on your models

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "projects")]
[DmMySqlFilteredView("my_projects", Where = "organization_id = current_org_id()")]
[DmMySqlGrant("app", DmMySqlTablePrivileges.ReadWrite, On = "my_projects")]
public class Project { /* ... */ }
```

```sql [SQL]
CREATE SQL SECURITY DEFINER VIEW my_projects AS
  SELECT * FROM projects WHERE organization_id = current_org_id()
  WITH CASCADED CHECK OPTION;

GRANT SELECT, INSERT, UPDATE, DELETE ON my_projects TO app; -- no permissions on projects
```

:::

Your application then uses `my_projects` in its queries, and not `projects`.

| Attribute | What it does |
|-----------|--------------|
| `[DmMySqlFilteredView(name)]` | Creates a view with the rows that meet `Where`. A table can have more than one. |
| `[DmMySqlGrant(role, privileges)]` | Gives a role or user permissions. With `On`, they are on that view. Without it, they are on the table itself. |
| `[DmMySqlDroppedFilteredViews(names)]` | Drops views that the table no longer has. |

Note the following:

- **Users cannot write a row that the view does not show.** The database refuses the write (`WITH CASCADED CHECK OPTION`). To turn this off, set `CheckWrites = false`.
- **The database cannot write through every view.** For example, it refuses if the condition reads the same table again in a subquery. The migrator then stops with the error of the database. Set `CheckWrites = false` for such a view, and grant only `Select`.
- **The view has the same columns as the table.** When the migrator adds, renames or drops a column, it also updates the view.
- **The view reads the table with the permissions of the account that created it.** If you drop that account, the view stops working.
- **The migrator does not replace a view that you created yourself.** If a view with this name exists already, the run stops with an error. Drop the view, or use another name. In MySQL and MariaDB, the permissions stay with the name, so the new view has them too.
- **The attributes do not create the user or the function.** Create them first, for example in a [`BeforeChanges` hook](./migrations#dropping-and-creating-a-view-around-a-run).
- **Do not give the application permissions on the table or on the whole database.** It could then read the table without the view. The migrator reports permissions on the table as [drift](./extension-methods/reconciliation-methods#drift), but it does not look at permissions on the whole database.
- **`{schema}.` before a table name has no effect here.** You can therefore use the same condition as on the other databases.

The permissions on the view control what the application can do:

- For a read-only table, grant only `Select`.
- For an append-only table, grant `Select` and `Insert`.

### Organization rows plus global rows on MySQL

Create two views. The application reads from the first and writes to the second:

::: code-group

```csharp [DapperMatic]
[DmTable(tableName: "templates")]
[DmMySqlFilteredView("all_templates", Where = "organization_id = current_org_id() OR organization_id IS NULL")]
[DmMySqlFilteredView("my_templates", Where = "organization_id = current_org_id()")]
[DmMySqlGrant("app", DmMySqlTablePrivileges.Select, On = "all_templates")]
[DmMySqlGrant("app", DmMySqlTablePrivileges.ReadWrite, On = "my_templates")]
public class Template { /* ... */ }
```

```sql [SQL]
CREATE SQL SECURITY DEFINER VIEW all_templates AS
  SELECT * FROM templates WHERE organization_id = current_org_id() OR organization_id IS NULL;

CREATE SQL SECURITY DEFINER VIEW my_templates AS
  SELECT * FROM templates WHERE organization_id = current_org_id()
  WITH CASCADED CHECK OPTION;

GRANT SELECT ON all_templates TO app;
GRANT SELECT, INSERT, UPDATE, DELETE ON my_templates TO app;
```

:::

### Several organizations at once on MySQL

`DmSession` joins the items of a list with commas, and `FIND_IN_SET` searches such a list:

```csharp
await db.MySql().CreateSessionValueFunctionIfNotExistsAsync(null, "current_org_ids", "organization_ids", typeof(string));
```

```csharp
[DmTable(tableName: "sites")]
[DmMySqlFilteredView("my_sites", Where = "FIND_IN_SET(organization_id, current_org_ids())")]
public class Site { /* ... */ }
```

This condition cannot use an index, so add another condition for a large table.

### Things to watch for on MySQL and MariaDB

- **Any SQL on the connection can change the variable**, as on PostgreSQL. Always pass values to queries as parameters.
- **Neither database can undo a schema change.** If a run fails, the changes that it made stay. The application has no access to a new table until its view and permissions exist, so nothing is open in the meantime. Correct the problem and run the migrator again.
- **Permissions stay with the name of a view.** If you rename a view, the migrator gives the permissions in your model on the new name. Permissions that you gave by hand do not follow.

For all methods, see [MySQL Methods](./extension-methods/mysql-methods).

## With Migrations

### Policies on models

These rules apply to policies on PostgreSQL and SQL Server, and to filtered views on MySQL and MariaDB.

Run the migrator as the account that owns the tables. It applies the policies after it creates all tables and foreign keys. On PostgreSQL and SQL Server, a run uses one transaction, so other connections never see a new table without its policies.

- **A changed policy is updated**, even if you set `ApplySafeAlterations` to `false`. The migrator compares the policy in the database with your model, so it also finds a change that someone made by hand. It checks a table when its model changes, or when you use `force: true`.
- **A policy that cannot be created stops the run.** For example, the role does not exist. PostgreSQL and SQL Server roll back every change, and you get the exception. The migrator does not skip the policy, because that could leave a table open.
- **A policy that is not in the model is reported as [drift](./extension-methods/reconciliation-methods#drift)** and stays. Check these reports: PostgreSQL combines policies with `OR`, so an extra policy can give more access. To drop it, add its name to `[DmPostgreSqlDroppedPolicies]`, `[DmSqlServerDroppedPolicies]` or `[DmMySqlDroppedFilteredViews]`.
- **Extra permissions are also reported as drift.** The migrator only adds permissions. To take one away, call `RevokeAsync`, for example `db.PostgreSql().RevokeAsync`.
- **To rename a policy**, put the old name in `PreviousNames`.
- **You can change or drop a column that a policy uses.** The migrator drops the policies in your model that use the column, makes the change, and creates them again. This includes policies on other tables, if the migrator has the models of those tables. It creates each policy as the model declares it, and lists it in `ProviderElementChanges` of that table. A policy that is not in any of these models still blocks the change.
- **An older version of your application does not restore an old policy.** Its outcome is [`Superseded`](./migrations#when-the-rename-happens). To go back to the old policy, run the old model once with `force: true`.

To compare a policy on PostgreSQL, the migrator creates a temporary table and rolls it back. The role therefore needs the `TEMPORARY` permission on the database, which every role has by default. Without it, the migrator applies the policies again each time it checks the table.

On MySQL and MariaDB, the migrator writes the condition from your model into the view and compares that. If someone edits only the rest of the view by hand, the migrator does not notice.

You can also do these steps yourself:

```csharp
var pg = db.PostgreSql(); // throws NotSupportedException on other databases

await pg.CreatePolicyIfNotExistsAsync<Project>(
    new DmPostgreSqlPolicy("reporting_read", "true", command: DmPostgreSqlPolicyCommand.Select, roles: ["reporting"]));
await pg.GrantAsync<Project>("reporting", DmPostgreSqlTablePrivileges.Select);

foreach (var policy in await pg.GetPoliciesAsync<Project>())
{
    Console.WriteLine($"{policy.Name}: {policy.Using}");
}
```

`db.SqlServer()` and `db.MySql()` have methods like these too. For all methods, see [PostgreSQL Methods](./extension-methods/postgresql-methods), [SQL Server Methods](./extension-methods/sql-server-methods) and [MySQL Methods](./extension-methods/mysql-methods). If your connection already has a transaction, pass it to these methods and to `ReconcileTableAsync`.

`CreateTableIfNotExistsAsync` creates the policies of a new table. [`ReconcileTableAsync`](./extension-methods/reconciliation-methods) adds missing policies. It changes a policy only with `applySafeAlterations: true`, and drops one only with `applyDrops: true`.

### Policy scripts

If you write the policies in SQL, first run the migrator and then run your script.

PostgreSQL has no `CREATE POLICY IF NOT EXISTS` command. To make the script safe to run again, drop each policy before you create it. Do this in one transaction, so that other connections never use the table without its policy:

```sql
BEGIN;
ALTER TABLE projects ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS org_member ON projects;
CREATE POLICY org_member ON projects FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());
COMMIT;
```

PostgreSQL and SQL Server do not let you drop a column that a policy uses, or change its type. If the policy comes from a script, drop it, run the migration, and then create it again.

## Testing Your Policies

Connect as the application role when you test. On PostgreSQL, policies do not apply to the owner or to a superuser. For each table, check the following:

1. Set one organization's ID. You can see its rows, but not the rows of another organization.
2. Insert a row for another organization. The command fails.
3. Update and delete another organization's row. Nothing changes.
4. Reuse a pooled connection without setting a value. You see no organization's rows, and no error occurs.
