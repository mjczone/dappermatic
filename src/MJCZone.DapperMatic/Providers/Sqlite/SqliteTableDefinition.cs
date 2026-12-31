using System.Text;

namespace MJCZone.DapperMatic.Providers.Sqlite;

/// <summary>
/// The CREATE TABLE statement of a table that exists. It is changed in place, so that everything else in it stays, also what a
/// <see cref="Models.DmTable"/> cannot express, such as generated columns, collations, STRICT and types that DapperMatic does not know.
/// </summary>
internal sealed class SqliteTableDefinition
{
    private readonly string _head;
    private readonly string _tail;
    private readonly List<SqliteTableItem> _items = [];

    private SqliteTableDefinition(string tableName, string head, string tail)
    {
        TableName = tableName;
        _head = head;
        _tail = tail;
    }

    /// <summary>
    /// Gets the name of the table.
    /// </summary>
    public string TableName { get; }

    /// <summary>
    /// Gets the columns and the constraints of the table.
    /// </summary>
    public IReadOnlyList<SqliteTableItem> Items => _items;

    /// <summary>
    /// Gets a value indicating whether the table is a virtual table. What is in its parentheses is up to its module.
    /// </summary>
    public bool IsVirtual { get; private init; }

    /// <summary>
    /// Gets the names of all columns.
    /// </summary>
    public IEnumerable<string> ColumnNames => _items.Where(i => i.ColumnName is not null).Select(i => i.ColumnName!);

    /// <summary>
    /// Gets the names of the columns that can be written, which are all but the generated ones.
    /// </summary>
    public IEnumerable<string> WritableColumnNames =>
        _items
            .Where(i => i.ColumnName is not null && i.GetClauses().All(c => c.Type != SqliteClauseType.Generated))
            .Select(i => i.ColumnName!);

    /// <summary>
    /// Gets a value indicating whether the table has an AUTOINCREMENT column.
    /// </summary>
    public bool HasAutoIncrement => _items.Any(i => i.GetClauses().Any(c => c.IsAutoIncrement));

    /// <summary>
    /// Reads the statement of a table.
    /// </summary>
    /// <param name="sql">The CREATE TABLE statement, as SQLite stores it.</param>
    /// <returns>The definition.</returns>
    /// <exception cref="NotSupportedException">The statement has another form.</exception>
    public static SqliteTableDefinition Parse(string sql)
    {
        var tokens = SqliteToken.Split(sql);
        if (tokens.Count > 3 && tokens[1].Is("VIRTUAL"))
        {
            return new SqliteTableDefinition(tokens[3].Name, sql, string.Empty) { IsVirtual = true };
        }

        var body = tokens.FindIndex(t => t.IsGroup);
        if (body < 1)
        {
            throw new NotSupportedException($"DapperMatic cannot read this SQLite table: {sql}");
        }

        var start = tokens[body].Start + 1;
        var end = tokens[body].End - 1;
        var definition = new SqliteTableDefinition(tokens[body - 1].Name, sql[..start], sql[end..]);
        var inner = sql[start..end];
        var itemStart = 0;
        foreach (var comma in SqliteToken.Split(inner).Where(t => t.Is(",")))
        {
            definition._items.Add(new SqliteTableItem(inner[itemStart..comma.Start]));

            // ToSql writes a line break and a space after a comma
            itemStart = comma.End;
            while (itemStart < inner.Length && char.IsWhiteSpace(inner[itemStart]))
            {
                itemStart++;
            }
        }

        definition._items.Add(new SqliteTableItem(inner[itemStart..]));
        return definition;
    }

    /// <summary>
    /// Reads the constraints and the other clauses of all columns and of the table, with a name for each constraint.
    /// </summary>
    /// <returns>Each clause, and the column or the constraint of the table that it is in.</returns>
    public List<(SqliteTableItem Item, SqliteClause Clause)> GetClauses()
    {
        var clauses = _items.SelectMany(i => i.GetClauses().Select(c => (Item: i, Clause: c))).ToList();
        var checks = 0;
        foreach (var (item, clause) in clauses)
        {
            clause.ConstraintName ??= GenerateConstraintName(item, clause, checks);
            checks += clause.Type == SqliteClauseType.Check ? 1 : 0;
        }

        return clauses;
    }

    /// <summary>
    /// Adds a column after the others.
    /// </summary>
    /// <param name="columnDefinition">The definition of the column.</param>
    public void AddColumn(string columnDefinition) =>
        _items.Insert(_items.FindLastIndex(i => i.ColumnName is not null) + 1, new SqliteTableItem(columnDefinition));

    /// <summary>
    /// Drops a column, with the keys and unique constraints that have it, as the other databases do.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <exception cref="InvalidOperationException">A check or a generated column uses the column.</exception>
    public void DropColumn(string columnName)
    {
        _items.Remove(GetColumn(columnName));
        DropClauses(
            GetClauses()
                .Where(c =>
                    c.Clause.Type is SqliteClauseType.PrimaryKey or SqliteClauseType.Unique or SqliteClauseType.ForeignKey
                    && c.Clause.Columns.Any(k => k.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase))
                )
        );

        // SQLite can take a name in double quotes for a string when there is no such column, and then does not refuse it
        var user = GetClauses()
            .Where(c => c.Clause.Type is SqliteClauseType.Check or SqliteClauseType.Generated)
            .FirstOrDefault(c =>
                SqliteToken
                    .Split(c.Clause.Expression ?? string.Empty, group: false)
                    .Any(t => t.Text[0] == '"' && t.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase))
            )
            .Item;
        if (user is not null)
        {
            throw new InvalidOperationException(
                $"Cannot drop column '{columnName}' of table '{TableName}' while this uses it: {user.Text.Trim()}"
            );
        }
    }

    /// <summary>
    /// Changes the type of a column, and whether it allows nulls.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="sqlType">The new type.</param>
    /// <param name="isNullable">Whether the column allows nulls.</param>
    /// <param name="nullableClause">The clause that says so.</param>
    public void AlterColumn(string columnName, string sqlType, bool isNullable, string nullableClause)
    {
        var column = GetColumn(columnName);
        column.SetColumnType(sqlType);
        var clauses = column.GetClauses();
        if (clauses.Any(c => c.Type == SqliteClauseType.NotNull) != isNullable)
        {
            return;
        }

        // Backwards, because the positions after a dropped clause change
        foreach (
            var clause in clauses.Where(c => c.Type is SqliteClauseType.NotNull or SqliteClauseType.Null).Reverse()
        )
        {
            column.DropClause(clause);
        }

        column.AddClause(nullableClause);
    }

    /// <summary>
    /// Gives a generated column another expression.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="generatedClause">The new clause.</param>
    public void ReplaceGeneratedClause(string columnName, string generatedClause)
    {
        var column = GetColumn(columnName);
        column.ReplaceClause(column.GetClauses().First(c => c.Type == SqliteClauseType.Generated), generatedClause);
    }

    /// <summary>
    /// Gives a column another collation.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="collateClause">The new clause.</param>
    public void ReplaceCollation(string columnName, string collateClause)
    {
        var column = GetColumn(columnName);
        var clauses = column.GetClauses().FindAll(c => c.Type == SqliteClauseType.Collate);
        if (clauses.Count == 0)
        {
            column.AddClause(collateClause);
            return;
        }

        // SQLite uses the last one
        column.ReplaceClause(clauses[^1], collateClause);
    }

    /// <summary>
    /// Adds a clause to a column.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="clause">The clause.</param>
    public void AddToColumn(string columnName, string clause) => GetColumn(columnName).AddClause(clause);

    /// <summary>
    /// Adds a constraint to the table.
    /// </summary>
    /// <param name="constraint">The definition of the constraint.</param>
    public void AddConstraint(string constraint) => _items.Add(new SqliteTableItem(constraint));

    /// <summary>
    /// Drops a constraint. Of two without a name on one column, which get the same name, this drops the first.
    /// </summary>
    /// <param name="type">The type of the constraint.</param>
    /// <param name="constraintName">The name, or the one that DapperMatic gives a constraint without a name.</param>
    public void DropConstraint(SqliteClauseType type, string constraintName) =>
        DropClauses(FindConstraints(type, constraintName).Take(1));

    /// <summary>
    /// Drops the primary key.
    /// </summary>
    public void DropPrimaryKey() => DropClauses(GetClauses().Where(c => c.Clause.Type == SqliteClauseType.PrimaryKey));

    /// <summary>
    /// Renames a constraint.
    /// </summary>
    /// <param name="type">The type of the constraint.</param>
    /// <param name="constraintName">The name, or the one that DapperMatic gives a constraint without a name.</param>
    /// <param name="quotedNewName">The new name, in quotes.</param>
    public void RenameConstraint(SqliteClauseType type, string constraintName, string quotedNewName)
    {
        var (item, clause) = FindConstraints(type, constraintName)[0];
        item.RenameClause(clause, quotedNewName);
    }

    /// <summary>
    /// Gets the CREATE TABLE statement.
    /// </summary>
    /// <returns>The statement.</returns>
    public string ToSql()
    {
        // Each item ends with a line break, because it can end with a comment
        var sql = new StringBuilder(_head);
        sql.AppendJoin("\n, ", _items.Select(i => i.Text.TrimEnd()));
        return sql.Append('\n').Append(_tail).ToString();
    }

    private SqliteTableItem GetColumn(string columnName) =>
        _items.First(i => i.ColumnName?.Equals(columnName, StringComparison.OrdinalIgnoreCase) == true);

    private List<(SqliteTableItem Item, SqliteClause Clause)> FindConstraints(
        SqliteClauseType type,
        string constraintName
    ) =>
        [
            .. GetClauses()
                .Where(c =>
                    c.Clause.Type == type
                    && c.Clause.ConstraintName?.Equals(constraintName, StringComparison.OrdinalIgnoreCase) == true
                ),
        ];

    private void DropClauses(IEnumerable<(SqliteTableItem Item, SqliteClause Clause)> clauses)
    {
        // Backwards, because the positions after a dropped clause change
        foreach (var (item, clause) in clauses.Reverse())
        {
            item.DropClause(clause);
        }

        _items.RemoveAll(i => i.ColumnName is null && i.GetClauses().Count == 0);
    }

    private string? GenerateConstraintName(SqliteTableItem item, SqliteClause clause, int checksBefore)
    {
        string[] columns = item.ColumnName is null ? [.. clause.Columns.Select(c => c.ColumnName)] : [item.ColumnName];
        return clause.Type switch
        {
            SqliteClauseType.PrimaryKey => DbProviderUtils.GeneratePrimaryKeyConstraintName(TableName, columns),
            SqliteClauseType.Unique => DbProviderUtils.GenerateUniqueConstraintName(TableName, columns),
            SqliteClauseType.Default => DbProviderUtils.GenerateDefaultConstraintName(TableName, columns[0]),
            SqliteClauseType.Check => DbProviderUtils.GenerateCheckConstraintName(
                TableName,
                item.ColumnName ?? (checksBefore > 0 ? $"{checksBefore}" : string.Empty)
            ),
            SqliteClauseType.ForeignKey when clause.ReferencedTableName is not null =>
                DbProviderUtils.GenerateForeignKeyConstraintName(
                    TableName,
                    columns,
                    clause.ReferencedTableName,
                    [.. clause.ReferencedColumns.Select(c => c.ColumnName)]
                ),
            _ => null,
        };
    }
}
