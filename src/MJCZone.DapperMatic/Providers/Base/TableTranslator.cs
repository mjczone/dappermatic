using System.Security.Cryptography;
using System.Text;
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
    private readonly List<DmIndex> _uniqueIndexes = [];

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
        if (_writer is not null)
        {
            _writer.SourceLikeMatchesCase = _reader?.LikeMatchesCase;
        }

        copy.Columns = [.. copy.Columns.Select(TranslateType).Where(TranslateGenerated)];
        LeaveOutUsersOfMissingColumns(copy);
        _reader = source.CreateExpressionReader(
            table.Columns.FindAll(c => copy.Columns.Exists(t => IsSame(t.ColumnName, c.ColumnName)))
        );

        TranslateDefaults(copy);
        TranslateChecks(copy);
        TranslateKeys(copy);
        TranslateIndexes(copy);
        TranslateAutoIncrement(copy);
        TranslateNames(copy);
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
                    HasOneNull = c.HasOneNull,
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
        if (column.Length >= UnlimitedLength || (column.DotnetType == typeof(string) && column.Length > target.MaxTextLength))
        {
            if (column.Length < UnlimitedLength)
            {
                _notTranslated.Add(
                    new DmUntranslatedPart(
                        DmSchemaElementType.Column,
                        column.ColumnName,
                        $"a length of {column.Length}",
                        $"{target.ProviderType} has no text with a limit that long, so the translated column has no limit",
                        isLeftOut: false
                    )
                );
            }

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
                !target.AllowsGeneratedInGenerated && FindGeneratedColumnIn(sql, column) is { } other
                    ? throw new SqlTranslationException(
                        $"{target.ProviderType} does not allow another generated column, such as '{other}', in the expression"
                    )
                    : writer.WriteGenerated(reader.ReadGenerated(sql, column), column, _columnTypes[column.ColumnName])
        );
        column.GeneratedExpression = translated;
        return translated is not null;
    }

    private string? FindGeneratedColumnIn(string sql, DmColumn column) =>
        table
            .Columns.Find(c =>
                !IsSame(c.ColumnName, column.ColumnName)
                && c.GetGeneratedExpression(source.ProviderType) is not null
                && SqlExpressionText.Mentions(sql, c.ColumnName)
            )
            ?.ColumnName;

    // A generated column that is left out can take others along
    private void LeaveOutUsersOfMissingColumns(DmTable copy)
    {
        var isDone = false;
        while (!isDone)
        {
            isDone = true;
            foreach (var column in table.Columns.Where(c => copy.Columns.Exists(t => IsSame(t.ColumnName, c.ColumnName))))
            {
                if (
                    column.GetGeneratedExpression(source.ProviderType) is { } sql
                    && table.Columns.Find(c =>
                        !copy.Columns.Exists(t => IsSame(t.ColumnName, c.ColumnName))
                        && SqlExpressionText.Mentions(sql, c.ColumnName)
                    ) is
                    { } missing
                )
                {
                    copy.Columns.RemoveAll(c => IsSame(c.ColumnName, column.ColumnName));
                    LeaveOut(
                        DmSchemaElementType.Column,
                        column.ColumnName,
                        sql,
                        $"column '{missing.ColumnName}' is left out"
                    );
                    isDone = false;
                    break;
                }
            }
        }
    }

    private static List<DmColumn> FindNullable(DmTable copy, IEnumerable<DmOrderedColumn> keys) =>
        copy.Columns.FindAll(c =>
            c is { IsNullable: true, IsPrimaryKey: false } && keys.Any(k => IsSame(k.ColumnName, c.ColumnName))
        );

    // The rows that a unique index of SQL Server must have, to refuse what a unique one of another database refuses
    private static SqlExpression WithoutNulls(IEnumerable<DmColumn> columns, SqlExpression? condition) =>
        columns
            .Select(SqlExpression? (c) =>
                new SqlExpression.IsNull(
                    new SqlExpression.Column(c.ColumnName, SqlExpressionReader.GetKind(c)),
                    IsNot: true
                )
            )
            .Prepend(condition)
            .OfType<SqlExpression>()
            .Aggregate((left, right) => new SqlExpression.Binary(SqlOperator.And, left, right, SqlValueKind.Condition));

    private void NoteNulls(DmSchemaElementType elementType, string name, IEnumerable<DmColumn> columns, string reason) =>
        _notTranslated.Add(
            new DmUntranslatedPart(
                elementType,
                name,
                $"UNIQUE ({string.Join(", ", columns.Select(c => c.ColumnName))})",
                reason,
                isLeftOut: false
            )
        );

    // Constraints and indexes get a shorter name. That of a table or a column can be in SQL that DapperMatic does not see.
    private void TranslateNames(DmTable copy)
    {
        if (target.MaxNameLength is not { } limit)
        {
            return;
        }

        bool IsTooLong(string name) => Encoding.UTF8.GetByteCount(name) > limit;

        void Note(DmSchemaElementType elementType, string name, string reason) =>
            _notTranslated.Add(
                new DmUntranslatedPart(
                    elementType,
                    name,
                    null,
                    $"a name has at most {limit} characters in {target.ProviderType}, {reason}",
                    isLeftOut: false
                )
            );

        string Shorten(DmSchemaElementType elementType, string name)
        {
            if (!IsTooLong(name))
            {
                return name;
            }

            // The hash keeps two long names with the same start apart
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)))[..8].ToLowerInvariant();
            var start = name;
            while (Encoding.UTF8.GetByteCount(start) > limit - hash.Length - 1)
            {
                start = start[..^1];
            }

            var shorter = $"{start}_{hash}";
            Note(elementType, name, $"so its name is now '{shorter}'");
            return shorter;
        }

        if (IsTooLong(copy.TableName))
        {
            Note(DmSchemaElementType.Table, copy.TableName, "so give the table a shorter one");
        }

        foreach (var column in copy.Columns.Where(c => IsTooLong(c.ColumnName)))
        {
            Note(DmSchemaElementType.Column, column.ColumnName, "so give the column a shorter one");
        }

        if (copy.PrimaryKeyConstraint is { } key)
        {
            key.ConstraintName = Shorten(DmSchemaElementType.PrimaryKeyConstraint, key.ConstraintName);
        }

        // MySQL has a constraint and an index for one unique key, and lists its name twice
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string ShortenOnce(DmSchemaElementType elementType, string name) =>
            names.TryGetValue(name, out var known) ? known : names[name] = Shorten(elementType, name);

        copy.UniqueConstraints.ForEach(c =>
            c.ConstraintName = ShortenOnce(DmSchemaElementType.UniqueConstraint, c.ConstraintName)
        );
        copy.Indexes.ForEach(i => i.IndexName = ShortenOnce(DmSchemaElementType.Index, i.IndexName));
        copy.CheckConstraints.ForEach(c =>
            c.ConstraintName = Shorten(DmSchemaElementType.CheckConstraint, c.ConstraintName)
        );
        copy.DefaultConstraints.ForEach(c =>
            c.ConstraintName = Shorten(DmSchemaElementType.DefaultConstraint, c.ConstraintName)
        );
        copy.ForeignKeyConstraints.ForEach(c =>
            c.ConstraintName = Shorten(DmSchemaElementType.ForeignKeyConstraint, c.ConstraintName)
        );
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
            const DmSchemaElementType Type = DmSchemaElementType.UniqueConstraint;
            if (CanHaveKey(copy, Type, unique.ConstraintName, unique.Columns))
            {
                var nullable = FindNullable(copy, unique.Columns);
                var hasOneNull = source.HasOneNullInUnique || unique.HasOneNull;
                if (nullable.Count == 0 || hasOneNull == target.HasOneNullInUnique)
                {
                    return false;
                }

                if (hasOneNull)
                {
                    NoteNulls(Type, unique.ConstraintName, nullable, $"{target.ProviderType} allows several rows with NULL");
                    return false;
                }

                NoteNulls(
                    Type,
                    unique.ConstraintName,
                    nullable,
                    $"{target.ProviderType} allows only one row with NULL in a unique constraint, so it is a unique index on "
                        + "the rows without NULL. A foreign key cannot reference it."
                );
                _uniqueIndexes.Add(
                    new DmIndex(unique.ConstraintName, [.. CopyKeys(unique.Columns)], isUnique: true)
                    {
                        Condition = _writer!.WriteIndexCondition(WithoutNulls(nullable, null)),
                        PreviousNames = [.. unique.PreviousNames],
                    }
                );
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
                if (!ReferencesUniqueIndex(copy, foreignKey))
                {
                    return false;
                }

                LeaveOut(
                    DmSchemaElementType.ForeignKeyConstraint,
                    foreignKey.ConstraintName,
                    $"REFERENCES {foreignKey.ReferencedTableName} ({string.Join(", ", foreignKey.ReferencedColumns.Select(c => c.ColumnName))})",
                    $"the unique constraint that it references is an index without the rows with NULL in {target.ProviderType}"
                );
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

    /// <summary>
    /// Determines whether a foreign key references a unique constraint of its own table that became an index.
    /// </summary>
    private bool ReferencesUniqueIndex(DmTable copy, DmForeignKeyConstraint foreignKey) =>
        foreignKey.ReferencedSchemaName is null
        && IsSame(foreignKey.ReferencedTableName, copy.TableName)
        && _uniqueIndexes.Exists(index =>
            index.Columns.Count == foreignKey.ReferencedColumns.Count
            && index.Columns.TrueForAll(c =>
                foreignKey.ReferencedColumns.Exists(r => IsSame(r.ColumnName, c.ColumnName))
            )
        );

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
        copy.Indexes.AddRange(_uniqueIndexes.Where(u => !copy.Indexes.Exists(i => IsSame(i.IndexName, u.IndexName))));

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
        var nullable =
            index.IsUnique && source.HasOneNullInUnique != target.HasOneNullInUnique
                ? FindNullable(copy, index.Columns.Where(c => c.Expression is null))
                : [];
        if (source.HasOneNullInUnique)
        {
            var words = condition is null ? null : SqlExpressionText.WithoutNameQuotes(condition);
            nullable.RemoveAll(c =>
                words?.Contains($"{c.ColumnName} IS NOT NULL", StringComparison.OrdinalIgnoreCase) == true
            );
            if (nullable.Count > 0)
            {
                NoteNulls(Type, name, nullable, $"{target.ProviderType} allows several rows with NULL");
            }
        }
        else if (nullable.Count > 0)
        {
            // The mark on the column would bring a constraint along
            if (index.Columns.Count == 1)
            {
                nullable[0].IsUnique = false;
            }

            // MySQL lists the constraint of a unique index too
            if (!_uniqueIndexes.Exists(u => IsSame(u.IndexName, name)))
            {
                NoteNulls(
                    Type,
                    name,
                    nullable,
                    $"{target.ProviderType} allows only one row with NULL in a unique index, so the index has only the rows "
                        + "without NULL"
                );
            }

            condition = TranslateSql(
                Type,
                name,
                condition ?? string.Empty,
                (reader, writer) =>
                    writer.WriteIndexCondition(
                        WithoutNulls(nullable, index.Condition is { } sql ? reader.ReadCondition(sql) : null)
                    )
            );
            if (condition is null)
            {
                return null;
            }
        }

        if (condition is not null && target.HasIndexConditions && (source.HasOneNullInUnique || nullable.Count == 0))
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
        else if (condition is not null && !target.HasIndexConditions)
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
        var keys = columns.Select(c => c.ColumnName).ToList();
        var ownKeys = keys.Where(k => includedColumns?.Contains(k, StringComparer.OrdinalIgnoreCase) != true);
        if (
            target.DescribeLongKey(ownKeys.Where(_columnTypes.ContainsKey).Select(k => _columnTypes[k])) is { } longKey
        )
        {
            LeaveOut(elementType, name, null, longKey);
            return false;
        }

        foreach (var columnName in keys)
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
