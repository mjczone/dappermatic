using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// Translates one table for another kind of database.
/// </summary>
/// <param name="source">The methods of the database that the table is written for.</param>
/// <param name="target">The methods of the other database.</param>
/// <param name="table">The table.</param>
internal sealed class TableTranslator(DatabaseMethodsBase source, DatabaseMethodsBase target, DmTable table)
{
    // MySQL gives its unlimited texts a length, and this is the shortest one
    private const int UnlimitedLength = 65535;

    private readonly List<DmUntranslatedPart> _notTranslated = [];
    private readonly Dictionary<string, string> _columnTypes = new(StringComparer.OrdinalIgnoreCase);
    private readonly SqlExpressionWriter? _writer = target.CreateExpressionWriter();

    private SqlExpressionReader? _reader;

    /// <summary>
    /// Translates the table.
    /// </summary>
    /// <returns>The translated table, and what could not be translated.</returns>
    public DmTableTranslation Translate()
    {
        var copy = Copy();
        if (source.ProviderType == target.ProviderType)
        {
            return new DmTableTranslation(copy, []);
        }

        // SQL on the original columns is read with the kinds that they have there
        _reader = source.CreateExpressionReader(table.Columns);
        copy.Columns = [.. copy.Columns.Select(TranslateType).Where(TranslateGenerated)];
        _reader = source.CreateExpressionReader(
            table.Columns.FindAll(c => copy.Columns.Exists(t => IsSame(t.ColumnName, c.ColumnName)))
        );

        TranslateDefaults(copy);
        TranslateChecks(copy);
        TranslateKeys(copy);
        TranslateIndexes(copy);
        TranslateAutoIncrement(copy);
        copy.Comment = TranslateComment(DmSchemaElementType.Table, copy.TableName, copy.Comment);
        copy.Columns.ForEach(c =>
            c.Comment = TranslateComment(DmSchemaElementType.Column, c.ColumnName, c.Comment)
        );

        foreach (var element in table.ProviderElements.Where(e => e.ProviderType != target.ProviderType))
        {
            LeaveOut(
                DmSchemaElementType.ProviderElement,
                element.Name,
                string.Join(
                    "; ",
                    element.GetFacets().Where(f => f.Value is not null).Select(f => $"{f.Key}: {f.Value}")
                ),
                $"only {element.ProviderType} has a {element.Kind}"
            );
        }

        copy.ProviderElements = table.ProviderElements.FindAll(e => e.ProviderType == target.ProviderType);
        return new DmTableTranslation(copy, _notTranslated);
    }

    private static bool IsSame(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static List<DmOrderedColumn> CopyKeys(IEnumerable<DmOrderedColumn> keys) =>
        [.. keys.Select(k => new DmOrderedColumn(k.ColumnName, k.Order) { Expression = k.Expression })];

    // The model can be one that DmTableFactory shares, so nothing in it may change
    private DmTable Copy()
    {
        var schemaName =
            source.ProviderType != target.ProviderType && source.IsDefaultSchema(table.SchemaName)
                ? null
                : table.SchemaName;
        return new DmTable(
            schemaName,
            table.TableName,
            [.. table.Columns.Select(c => c.Copy())],
            table.PrimaryKeyConstraint is { } key
                ? new DmPrimaryKeyConstraint(key.ConstraintName, [.. CopyKeys(key.Columns)])
                {
                    PreviousNames = [.. key.PreviousNames],
                }
                : null,
            [
                .. table.CheckConstraints.Select(c => new DmCheckConstraint(
                    c.ColumnName,
                    c.ConstraintName,
                    c.Expression
                )
                {
                    PreviousNames = [.. c.PreviousNames],
                }),
            ],
            [
                .. table.DefaultConstraints.Select(c => new DmDefaultConstraint(
                    c.ColumnName,
                    c.ConstraintName,
                    c.Expression
                )
                {
                    PreviousNames = [.. c.PreviousNames],
                }),
            ],
            [
                .. table.UniqueConstraints.Select(c => new DmUniqueConstraint(
                    c.ConstraintName,
                    [.. CopyKeys(c.Columns)]
                )
                {
                    PreviousNames = [.. c.PreviousNames],
                }),
            ],
            [
                .. table.ForeignKeyConstraints.Select(c => new DmForeignKeyConstraint(
                    c.ConstraintName,
                    [.. CopyKeys(c.SourceColumns)],
                    c.ReferencedTableName,
                    [.. CopyKeys(c.ReferencedColumns)],
                    c.OnDelete,
                    c.OnUpdate
                )
                {
                    ReferencedSchemaName = c.ReferencedSchemaName,
                    PreviousNames = [.. c.PreviousNames],
                }),
            ],
            [
                .. table.Indexes.Select(i =>
                {
                    var index = i.With(CopyKeys(i.Columns), i.IncludedColumns, i.Condition);
                    index.OtherFeatures = i.OtherFeatures;
                    index.PreviousNames = [.. i.PreviousNames];
                    return index;
                }),
            ]
        )
        {
            Comment = table.Comment,
            PreviousNames = [.. table.PreviousNames],
            DroppedColumns = [.. table.DroppedColumns],
            DroppedConstraints = [.. table.DroppedConstraints],
            DroppedIndexes = [.. table.DroppedIndexes],
            ProviderElements = [.. table.ProviderElements],
        };
    }

    private void LeaveOut(DmSchemaElementType elementType, string name, string? sql, string reason) =>
        _notTranslated.Add(new DmUntranslatedPart(elementType, name, sql, reason, isLeftOut: true));

    // Gives the translated SQL, or null after it noted why there is none
    private string? TranslateSql(
        DmSchemaElementType elementType,
        string name,
        string sql,
        Func<SqlExpressionReader, SqlExpressionWriter, string> translate
    )
    {
        try
        {
            return _reader is null || _writer is null
                ? throw new SqlTranslationException("DapperMatic does not know the SQL of this database")
                : translate(_reader, _writer);
        }
        catch (SqlTranslationException exception)
        {
            LeaveOut(elementType, name, sql, exception.Message);
            return null;
        }
    }

    private void TranslateCollation(DmColumn column)
    {
        var own = column.Collations.GetValueOrDefault(target.ProviderType);
        var collation = column.GetCollation(source.ProviderType);
        column.Collations.Clear();
        if (own is not null)
        {
            column.SetCollation(target.ProviderType, own);
        }
        else if (collation is not null && !column.HasDatabaseCollation)
        {
            _notTranslated.Add(
                new DmUntranslatedPart(
                    DmSchemaElementType.Column,
                    column.ColumnName,
                    $"COLLATE {collation}",
                    "each database has collations of its own, and the translated column has the default one",
                    isLeftOut: false
                )
            );
        }
    }

    private DmColumn TranslateType(DmColumn column)
    {
        TranslateCollation(column);
        var sourceType = column.GetProviderDataType(source.ProviderType);
        column.ProviderDataTypes.Remove(source.ProviderType);
        if (column.Length >= UnlimitedLength)
        {
            column.Length = -1;
        }

        // Without a difference in the source, its texts can have any character
        if (sourceType is not null && !source.HasTextWithoutUnicode)
        {
            column.IsUnicode = null;
        }

        var targetType = target.GetColumnType(column);
        _columnTypes[column.ColumnName] = targetType;
        if (sourceType is null || column.GetProviderDataType(target.ProviderType) is not null)
        {
            return column;
        }

        var reason =
            source.DescribeOwnBehavior(sourceType)
            ?? (source.KnowsType(sourceType) ? null : $"DapperMatic does not know the type {sourceType}");
        if (reason is not null)
        {
            _notTranslated.Add(
                new DmUntranslatedPart(
                    DmSchemaElementType.Column,
                    column.ColumnName,
                    sourceType,
                    $"{reason}, and the translated column is an ordinary {targetType}",
                    isLeftOut: false
                )
            );
        }

        return column;
    }

    private bool TranslateGenerated(DmColumn column)
    {
        if (
            column.GeneratedExpressionFunc is not null
            || column.GetGeneratedExpression(source.ProviderType) is not { } sql
        )
        {
            return true;
        }

        var translated = TranslateSql(
            DmSchemaElementType.Column,
            column.ColumnName,
            sql,
            (reader, writer) =>
                writer.WriteGenerated(reader.ReadGenerated(sql, column), column, _columnTypes[column.ColumnName])
        );
        column.GeneratedExpression = translated;
        return translated is not null;
    }

    private void TranslateDefaults(DmTable copy)
    {
        // The default of a column can be in both places
        foreach (var column in copy.Columns.Where(c => c.DefaultExpressionFunc is null))
        {
            var constraint = copy.DefaultConstraints.Find(d => IsSame(d.ColumnName, column.ColumnName));
            if ((constraint?.Expression ?? column.DefaultExpression) is not { } sql || string.IsNullOrWhiteSpace(sql))
            {
                continue;
            }

            var translated = TranslateSql(
                DmSchemaElementType.DefaultConstraint,
                column.ColumnName,
                sql,
                (reader, writer) =>
                    reader.ReadDefault(sql, column) is { Kind: not SqlValueKind.Null } value
                        ? writer.WriteDefault(value, _columnTypes[column.ColumnName])
                        : string.Empty
            );

            // NULL is the default of a column that has none
            translated = string.IsNullOrEmpty(translated) ? null : translated;
            column.DefaultExpression = column.DefaultExpression is null ? null : translated;
            if (constraint is not null && translated is not null)
            {
                constraint.Expression = translated;
            }
            else if (constraint is not null)
            {
                copy.DefaultConstraints.Remove(constraint);
            }
        }

        copy.DefaultConstraints.RemoveAll(d => !copy.Columns.Exists(c => IsSame(c.ColumnName, d.ColumnName)));
    }

    private void TranslateChecks(DmTable copy)
    {
        string? TranslateCheck(string name, string sql) =>
            TranslateSql(
                DmSchemaElementType.CheckConstraint,
                name,
                sql,
                (reader, writer) => writer.WriteCheck(reader.ReadCondition(sql))
            );

        // The check of a column can be in both places
        foreach (var column in copy.Columns.Where(c => c.CheckExpressionFunc is null && c.CheckExpression is not null))
        {
            column.CheckExpression = copy.CheckConstraints.Exists(c => IsSame(c.ColumnName, column.ColumnName))
                ? null
                : TranslateCheck(
                    DbProviderUtils.GenerateCheckConstraintName(copy.TableName, column.ColumnName),
                    column.CheckExpression!
                );
        }

        copy.CheckConstraints =
        [
            .. copy.CheckConstraints.Where(check =>
            {
                check.Expression = TranslateCheck(check.ConstraintName, check.Expression) ?? string.Empty;
                return check.Expression.Length > 0;
            }),
        ];
    }

    private void TranslateKeys(DmTable copy)
    {
        DmColumn? Find(string name) => copy.Columns.Find(c => IsSame(c.ColumnName, name));

        if (
            copy.PrimaryKeyConstraint is { } key
            && !CanHaveKey(copy, DmSchemaElementType.PrimaryKeyConstraint, key.ConstraintName, key.Columns)
        )
        {
            copy.PrimaryKeyConstraint = null;
            copy.Columns.ForEach(c => c.IsPrimaryKey = false);
        }

        copy.UniqueConstraints.RemoveAll(unique =>
        {
            if (CanHaveKey(copy, DmSchemaElementType.UniqueConstraint, unique.ConstraintName, unique.Columns))
            {
                return false;
            }

            if (unique.Columns.Count == 1 && Find(unique.Columns[0].ColumnName) is { } column)
            {
                column.IsUnique = false;
            }

            return true;
        });

        copy.ForeignKeyConstraints.RemoveAll(foreignKey =>
        {
            foreignKey.ReferencedSchemaName = TranslateSchema(foreignKey.ReferencedSchemaName);
            foreignKey.OnDelete = target.GetSupportedAction(foreignKey.OnDelete);
            foreignKey.OnUpdate = target.GetSupportedAction(foreignKey.OnUpdate);
            if (
                CanHaveKey(
                    copy,
                    DmSchemaElementType.ForeignKeyConstraint,
                    foreignKey.ConstraintName,
                    foreignKey.SourceColumns
                )
            )
            {
                return false;
            }

            if (foreignKey.SourceColumns.Count == 1 && Find(foreignKey.SourceColumns[0].ColumnName) is { } column)
            {
                column.IsForeignKey = false;
            }

            return true;
        });

        foreach (var column in copy.Columns.Where(c => c.IsForeignKey))
        {
            column.ReferencedSchemaName = TranslateSchema(column.ReferencedSchemaName);
            column.OnDelete = column.OnDelete is { } onDelete ? target.GetSupportedAction(onDelete) : null;
            column.OnUpdate = column.OnUpdate is { } onUpdate ? target.GetSupportedAction(onUpdate) : null;
        }
    }

    private string? TranslateComment(DmSchemaElementType elementType, string name, string? comment)
    {
        var limit = target.GetMaxCommentLength(isOfColumn: elementType == DmSchemaElementType.Column);
        if (string.IsNullOrEmpty(comment) || (target.SupportsComments && !(comment.Length > limit)))
        {
            return comment;
        }

        // The table or column itself is there
        _notTranslated.Add(
            new DmUntranslatedPart(
                elementType,
                name,
                $"COMMENT '{comment}'",
                target.SupportsComments
                    ? $"a comment has at most {limit} characters in {target.ProviderType}"
                    : $"{target.ProviderType} has no comments",
                isLeftOut: false
            )
        );
        return null;
    }

    // After the keys and indexes, because MySQL and SQLite need one
    private void TranslateAutoIncrement(DmTable copy)
    {
        foreach (var column in copy.Columns.Where(c => c.IsAutoIncrement))
        {
            void Note(string sql, string reason) =>
                _notTranslated.Add(
                    new DmUntranslatedPart(DmSchemaElementType.Column, column.ColumnName, sql, reason, isLeftOut: false)
                );

            var (start, step) = (column.AutoIncrementStart, column.AutoIncrementStep);
            var refusal = target.DescribeAutoIncrementRefusal(copy, column);
            (column.AutoIncrementStart, column.AutoIncrementStep) = refusal is null
                ? target.GetSupportedAutoIncrement(start, step)
                : (null, null);
            if (refusal is not null)
            {
                column.IsAutoIncrement = false;
                Note("AUTO_INCREMENT", $"{refusal}, and the translated column is an ordinary one");
                continue;
            }

            if ((start ?? 1) != 1 && column.AutoIncrementStart is null)
            {
                Note(FormattableString.Invariant($"START WITH {start}"), $"{target.ProviderType} cannot start below 1");
            }

            if ((step ?? 1) != 1 && column.AutoIncrementStep is null)
            {
                Note(FormattableString.Invariant($"INCREMENT BY {step}"), $"{target.ProviderType} always counts by 1");
            }
        }
    }

    // An empty name is the default schema of the other database
    private string? TranslateSchema(string? schemaName) =>
        source.IsDefaultSchema(schemaName) ? string.Empty : schemaName;

    private void TranslateIndexes(DmTable copy)
    {
        var leftOut = new List<DmIndex>();
        copy.Indexes =
        [
            .. copy
                .Indexes.Select(index =>
                {
                    var translated = TranslateIndex(copy, index);
                    if (translated is null)
                    {
                        leftOut.Add(index);
                    }

                    return translated;
                })
                .OfType<DmIndex>(),
        ];

        // With its marks, the column would bring the index along
        foreach (var index in leftOut.Where(i => i.Columns.Count == 1))
        {
            bool IsOnSameColumn(IReadOnlyList<DmOrderedColumn> keys) =>
                keys.Count == 1 && IsSame(keys[0].ColumnName, index.Columns[0].ColumnName);

            var column = copy.Columns.Find(c => IsSame(c.ColumnName, index.Columns[0].ColumnName));
            if (column is null || copy.Indexes.Exists(i => i.ProviderType is null && IsOnSameColumn(i.Columns)))
            {
                continue;
            }

            column.IsIndexed = false;
            if (index.IsUnique && !copy.UniqueConstraints.Exists(u => IsOnSameColumn(u.Columns)))
            {
                column.IsUnique = false;
            }
        }
    }

    private DmIndex? TranslateIndex(DmTable copy, DmIndex index)
    {
        const DmSchemaElementType Type = DmSchemaElementType.Index;
        if (index.ProviderType == target.ProviderType)
        {
            return index;
        }

        var name = index.IndexName;
        if ((index.OtherFeatures ?? index.DescribeFeatures()) is { } features)
        {
            LeaveOut(Type, name, index.ToString(), $"it has features that only {source.ProviderType} has: {features}");
            return null;
        }

        if (index.Columns.Exists(c => c.Expression is not null) && !target.HasIndexExpressions)
        {
            LeaveOut(Type, name, index.ToString(), $"{target.ProviderType} has no expressions in indexes");
            return null;
        }

        if (index is { Condition: not null, IsUnique: true } && !target.HasIndexConditions)
        {
            LeaveOut(
                Type,
                name,
                index.ToString(),
                $"{target.ProviderType} has no conditions on indexes, and without its condition a unique index would refuse valid rows"
            );
            return null;
        }

        if (
            !CanHaveKey(
                copy,
                Type,
                name,
                index
                    .Columns.Where(c => c.Expression is null)
                    .Concat(index.IncludedColumns.Select(c => new DmOrderedColumn(c))),
                index.IncludedColumns
            )
        )
        {
            return null;
        }

        foreach (var key in index.Columns.Where(c => c.Expression is not null))
        {
            var sql = key.Expression!;
            var translated = TranslateSql(
                Type,
                name,
                sql,
                (reader, writer) => writer.WriteIndexKey(reader.ReadValue(sql))
            );
            if (translated is null)
            {
                return null;
            }

            key.Expression = translated;
        }

        var condition = index.Condition;
        if (condition is not null && target.HasIndexConditions)
        {
            condition = TranslateSql(
                Type,
                name,
                condition,
                (reader, writer) => writer.WriteIndexCondition(reader.ReadCondition(index.Condition!))
            );
            if (condition is null)
            {
                return null;
            }
        }
        else if (condition is not null)
        {
            _notTranslated.Add(
                new DmUntranslatedPart(
                    Type,
                    name,
                    condition,
                    $"{target.ProviderType} has no conditions on indexes, so the index has every row",
                    isLeftOut: false
                )
            );
            condition = null;
        }

        var includedColumns = index.IncludedColumns;
        if (includedColumns.Count > 0 && !target.HasIncludedColumns)
        {
            _notTranslated.Add(
                new DmUntranslatedPart(
                    Type,
                    name,
                    null,
                    $"{target.ProviderType} has no included columns, so the index is without {string.Join(", ", includedColumns)}",
                    isLeftOut: false
                )
            );
            includedColumns = [];
        }

        return index.With(index.Columns, includedColumns, condition);
    }

    private bool CanHaveKey(
        DmTable copy,
        DmSchemaElementType elementType,
        string name,
        IEnumerable<DmOrderedColumn> columns,
        IReadOnlyCollection<string>? includedColumns = null
    )
    {
        foreach (var columnName in columns.Select(c => c.ColumnName))
        {
            string? reason = null;
            if (!copy.Columns.Exists(c => IsSame(c.ColumnName, columnName)))
            {
                reason = $"column '{columnName}' is left out";
            }
            else if (
                includedColumns?.Contains(columnName, StringComparer.OrdinalIgnoreCase) != true
                && !target.CanBeInKey(_columnTypes[columnName])
            )
            {
                reason =
                    $"{target.ProviderType} does not allow the type {_columnTypes[columnName]} of column '{columnName}' here";
            }

            if (reason is not null)
            {
                LeaveOut(elementType, name, null, reason);
                return false;
            }
        }

        return true;
    }
}
