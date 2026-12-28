# Row-Level Security

With row-level security, the database itself decides which rows a query may read or write. A forgotten `WHERE organization_id = ...` then returns no other organization's rows, whether the query comes from Dapper, linq2db or anything else on the connection.

It takes two parts:

1. **Your application says who is asking**, on every connection it opens, with [`DmSession.SetAsync`](./errors-and-sessions#session-values-for-row-level-security).
2. **Policies in the database** compare each row to those values.

DapperMatic does the first part. It does not create policies or read them back, so the second part is SQL that you run yourself. This page is a collection of policies to start from.

| Database | Support |
|----------|---------|
| [PostgreSQL](#postgresql) | Policies per table and per command |
| [SQL Server](#sql-server) | Security policies, made of filter and block predicates |
| [MySQL and MariaDB](#mysql-and-mariadb) | None built in; views come close |
| SQLite | None, and `DmSession` does not support it |

The names are only examples: `app.organization_id` could as well be `app.tenant_id`, and `organization_id` any column.

## Setting the Values

Set the values each time you open a connection, before the first query:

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

Put this in the one place your application opens connections, so no code path can miss it. If one does, the policies below find no value and show no organization's rows.

PostgreSQL needs a dot in the name. SQL Server accepts the same names, so the same code works for both. MySQL and MariaDB are [different](#mysql-and-mariadb).

## PostgreSQL

### Roles, functions and turning it on

Superusers, roles with `BYPASSRLS` and a table's owner skip the policies. Create and migrate the tables as one role, and have the application connect as another:

```sql
CREATE ROLE app LOGIN;           -- the application
CREATE ROLE catalog_admin LOGIN; -- maintains the global data
CREATE ROLE service LOGIN;       -- background jobs
```

Read the session values in functions, so the policies stay short and the details are in one place:

```sql
CREATE FUNCTION current_org_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.organization_id', true), '')::uuid $$;

CREATE FUNCTION current_user_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.user_id', true), '')::uuid $$;
```

::: warning Do not leave out NULLIF
A setting that was never set is NULL, but once a pooled connection has been reset it is an empty string, and `''::uuid` is an error, as is `''::int`. Without `NULLIF` a policy works on a new connection, and later fails with `invalid input syntax for type uuid: ""` on a reused one that was given no value. With it the value is NULL, which matches no row.
:::

Then turn row-level security on for each table, and grant the application what it needs:

```sql
ALTER TABLE projects ENABLE ROW LEVEL SECURITY;
GRANT SELECT, INSERT, UPDATE, DELETE ON projects TO app;
```

A table with row-level security on and no policy shows no rows. A table without it shows every row, and that includes each new table you create, until you turn it on.

In a policy, `USING` decides which existing rows a command can see, and `WITH CHECK` which new or changed rows it may write.

### Organization member: read and write

```sql
CREATE POLICY org_member ON projects FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());
```

The `WITH CHECK` also refuses moving a row to another organization.

### Append only

For audit logs and events. There is no policy for `UPDATE` or `DELETE`, so neither finds a row:

```sql
CREATE POLICY org_read ON audit_events FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY org_append ON audit_events FOR INSERT
  WITH CHECK (organization_id = current_org_id());
```

`INSERT ... RETURNING` needs the `SELECT` policy as well as the `INSERT` one.

### Read only

For rows another role writes, such as invoices:

```sql
CREATE POLICY org_read ON invoices FOR SELECT
  USING (organization_id = current_org_id());
```

### Organization rows plus global rows

Global rows have no organization. Everyone reads them, and each organization writes only its own:

```sql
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

### Global catalog

Everyone reads, and only the `catalog_admin` role writes:

```sql
CREATE POLICY catalog_read ON countries FOR SELECT
  USING (true);

CREATE POLICY catalog_write ON countries FOR ALL TO catalog_admin
  USING (true)
  WITH CHECK (true);
```

### A user's own rows

```sql
CREATE POLICY own_rows ON user_settings FOR ALL
  USING (user_id = current_user_id())
  WITH CHECK (user_id = current_user_id());
```

### A user's own rows within the organization

Both conditions belong in one policy. As two policies they would be combined with `OR`, and show every row of the organization:

```sql
CREATE POLICY own_rows_in_org ON drafts FOR ALL
  USING (organization_id = current_org_id() AND user_id = current_user_id())
  WITH CHECK (organization_id = current_org_id() AND user_id = current_user_id());
```

### Everyone in the organization reads, the author writes

```sql
CREATE POLICY org_read ON comments FOR SELECT
  USING (organization_id = current_org_id());

CREATE POLICY author_write ON comments FOR ALL
  USING (organization_id = current_org_id() AND user_id = current_user_id())
  WITH CHECK (organization_id = current_org_id() AND user_id = current_user_id());
```

### Service or internal tables

Only the `service` role sees these rows:

```sql
CREATE POLICY service_only ON job_queue FOR ALL TO service
  USING (true)
  WITH CHECK (true);
```

To let background jobs work across organizations in a table that has other policies, add a policy like this one to it.

### Reports across organizations

A role that reads everything and writes nothing:

```sql
CREATE ROLE reporting LOGIN;
GRANT SELECT ON projects TO reporting;

CREATE POLICY reporting_read ON projects FOR SELECT TO reporting
  USING (true);
```

### Several organizations at once

For a parent organization that sees its children, or a user who belongs to several. `DmSession` joins a list with commas:

```csharp
await DmSession.SetAsync(connection, new Dictionary<string, object?>
{
    ["app.organization_ids"] = new[] { parentId, childId, otherChildId },
});
```

```sql
CREATE FUNCTION current_org_ids() RETURNS uuid[] LANGUAGE sql STABLE AS
$$ SELECT string_to_array(NULLIF(current_setting('app.organization_ids', true), ''), ',')::uuid[] $$;

CREATE POLICY any_of_my_orgs ON sites FOR ALL
  USING (organization_id = ANY (current_org_ids()))
  WITH CHECK (organization_id = ANY (current_org_ids()));
```

### A child table without the column

`order_lines` has no `organization_id`, but its order does. The policy on `orders` applies inside the subquery too:

```sql
CREATE POLICY org_member ON orders FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY through_order ON order_lines FOR ALL
  USING (EXISTS (SELECT 1 FROM orders o WHERE o.id = order_lines.order_id))
  WITH CHECK (EXISTS (SELECT 1 FROM orders o WHERE o.id = order_lines.order_id));
```

Repeating `organization_id` on the child table is usually faster, and simpler to check.

### Roles from a membership table

Every member reads, and only the organization's admins delete:

```sql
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

Write `documents.organization_id` in full: inside the subquery a plain `organization_id` is the one in `memberships`. Keep the policy on `memberships` itself simple, because a policy that queries its own table fails with "infinite recursion detected".

### Published rows

Everyone reads what is published, and the organization also reads its unpublished rows:

```sql
CREATE POLICY published_or_own ON articles FOR SELECT
  USING (is_published OR organization_id = current_org_id());
```

### Rows that lock

A posted entry can still be read, but no longer changed or deleted. An open entry can be changed, and posted:

```sql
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

### A boundary no other policy can widen

Policies are combined with `OR`, so each one you add can only show more. A `RESTRICTIVE` policy is combined with `AND` instead. It grants nothing by itself, so the table needs an ordinary policy too:

```sql
CREATE POLICY org_boundary ON contracts AS RESTRICTIVE FOR ALL TO app
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());

CREATE POLICY owner_access ON contracts FOR ALL
  USING (user_id = current_user_id())
  WITH CHECK (user_id = current_user_id());

CREATE POLICY shared_read ON contracts FOR SELECT
  USING (is_shared);
```

Here a shared contract is still visible only within its organization.

### Things to watch for on PostgreSQL

::: danger PgBouncer in transaction mode
Do not use `DmSession` through PgBouncer in transaction (or statement) mode, or through a hosted pooler that works the same way. The values belong to the server connection, which PgBouncer hands to another client after each transaction: that client could read this one's organization, and this one's next query could run without its own. Connect directly or use session mode. Otherwise set the values for one transaction only, at the start of every transaction:

```csharp
await using var tx = await connection.BeginTransactionAsync();
await connection.ExecuteAsync(
    "SELECT set_config('app.organization_id', @id, true)", // true: until the transaction ends
    new { id = organizationId.ToString() },
    tx
);
```
:::

- **Refused changes are often silent.** An `INSERT`, or an `UPDATE` that moves a row out of reach, fails with an error. An `UPDATE` or `DELETE` of rows the policy hides changes 0 rows and reports nothing. For an error, do not grant the permission: `GRANT SELECT, INSERT ON audit_events TO app`.
- **Settings are not secrets.** Any SQL on the connection can call `set_config`, including injected SQL. Use a separate role for admin and service access, as above, rather than a setting such as `app.is_admin`, and keep passing values as parameters.
- **An application that owns its tables** skips the policies, unless you add `ALTER TABLE projects FORCE ROW LEVEL SECURITY`. Nothing restricts a superuser.
- **Views run as their owner**, and so skip the policies when the owner does. On PostgreSQL 15 and later, create them `WITH (security_invoker = true)`.
- **`TRUNCATE` ignores policies.** Do not grant it to the application.
- **Foreign keys and unique constraints see every row.** A row can reference another organization's row by its id. To prevent that, make the key include the organization: `FOREIGN KEY (organization_id, project_id) REFERENCES projects (organization_id, id)`.
- **Index the column the policy compares**, usually `organization_id`, because every query now filters on it.

## SQL Server

A security policy adds predicates to a table. A **filter** predicate hides rows from every command, and a **block** predicate refuses writes with an error. Each is an inline function that returns a row when access is allowed:

```sql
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
```

`GO` separates batches in tools such as SSMS and `sqlcmd`. It is not SQL: from code, run each part as its own command.

The same cases as above:

```sql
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
```

What differs from PostgreSQL:

- **A table has one filter predicate**, so everything that makes a row visible goes into one function. There are no policies per role; test the role in the function.
- **Policies apply to everyone, `dbo` and `sysadmin` included.** A data fix run by an administrator sees no rows either, unless the function lets them through or the policy is turned off meanwhile with `ALTER SECURITY POLICY ... WITH (STATE = OFF)`.
- **A value is set once.** `DmSession` sets values read-only, so injected SQL cannot change them, and neither can you until the connection goes back to the pool.
- **A value holds up to 4,000 characters**, which is about 100 ids in a list.

## MySQL and MariaDB

Neither has row-level security. A view that filters on the session value, with the application allowed to use only the view, does much of the same:

```sql
CREATE FUNCTION current_org_id() RETURNS char(36) DETERMINISTIC NO SQL
  RETURN @organization_id;

CREATE SQL SECURITY DEFINER VIEW my_projects AS
  SELECT * FROM projects WHERE organization_id = current_org_id()
  WITH CASCADED CHECK OPTION;

GRANT SELECT, INSERT, UPDATE, DELETE ON my_projects TO 'app'@'%'; -- and nothing on projects itself
```

`WITH CASCADED CHECK OPTION` refuses inserting a row for another organization, or moving one there. The function is needed because a view cannot read a variable directly. For a read-only table grant only `SELECT` on the view, for an append-only one `SELECT` and `INSERT`. For organization rows plus global rows use two views, one to read from and one to write through:

```sql
CREATE SQL SECURITY DEFINER VIEW all_templates AS
  SELECT * FROM templates WHERE organization_id = current_org_id() OR organization_id IS NULL;

CREATE SQL SECURITY DEFINER VIEW my_templates AS
  SELECT * FROM templates WHERE organization_id = current_org_id()
  WITH CASCADED CHECK OPTION;

GRANT SELECT ON all_templates TO 'app'@'%';
GRANT SELECT, INSERT, UPDATE, DELETE ON my_templates TO 'app'@'%';
```

The value is a user variable, so set it without a dot or prefix:

```csharp
await DmSession.SetAsync(connection, new Dictionary<string, object?> { ["organization_id"] = organizationId });
```

The connection string needs `AllowUserVariables=True`, and with MySql.Data also `ConnectionReset=True`. See [Errors and Sessions](./errors-and-sessions#session-values-for-row-level-security). As on PostgreSQL, any SQL on the connection can change the variable.

## With Migrations

[`DmMigrator`](./migrations) and the other DapperMatic methods neither create nor report policies. Run them as the role that owns the tables, then run your policy script.

On PostgreSQL there is no `CREATE POLICY IF NOT EXISTS`, so make the script repeatable by dropping each policy first, in one transaction, so that no other connection sees the table without it:

```sql
BEGIN;
ALTER TABLE projects ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS org_member ON projects;
CREATE POLICY org_member ON projects FOR ALL
  USING (organization_id = current_org_id())
  WITH CHECK (organization_id = current_org_id());
COMMIT;
```

A policy also ties down the columns it uses: PostgreSQL and SQL Server refuse to change such a column's type or drop it. Drop the policy, make the change, and create the policy again.

## Testing Your Policies

Test as the application's role, not as the owner or a superuser, or every policy will seem to be missing. For each table, check at least that:

1. With one organization's id set, its own rows are visible and another organization's are not.
2. Inserting a row for another organization fails.
3. Updating and deleting another organization's row changes nothing.
4. With no value set, on a connection that was used before, no organization's rows are visible and nothing fails.
