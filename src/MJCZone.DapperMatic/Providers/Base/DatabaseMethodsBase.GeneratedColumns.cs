using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual async Task<bool> AlterGeneratedColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string generatedExpression,
        bool isStored = false,
        bool? isNullable = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(generatedExpression);

        var table = await GetTableAsync(db, schemaName, tableName, tx, cancellationToken).ConfigureAwait(false);
        var existing = table?.Columns.Find(c => c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            return false;
        }

        if (existing.GetGeneratedExpression(ProviderType) is null)
        {
            throw new InvalidOperationException(
                $"Column '{columnName}' of table '{tableName}' is an ordinary column. DapperMatic does not turn it into a "
                    + "generated one, because its values would be lost."
            );
        }

        var column = existing.Copy();
        column.GeneratedExpression = generatedExpression;
        column.IsStored |= isStored;
        column = await GetSupportedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false);
        column = column.Copy();
        column.IsNullable = isNullable ?? existing.IsNullable;
        ValidateExpression(generatedExpression);

        if (
            await IsSameGeneratedColumnAsync(db, column, existing, tx, cancellationToken).ConfigureAwait(false) != true
        )
        {
            await ReplaceGeneratedColumnAsync(db, table!, existing, column, tx, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc/>
    public virtual Task<DmColumn> GetSupportedColumnAsync(
        IDbConnection db,
        DmColumn column,
        DmColumn? existing = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.AutoIncrementStart is not null || column.AutoIncrementStep is not null)
        {
            if (!column.IsAutoIncrement || column.AutoIncrementStep == 0)
            {
                throw new ArgumentException(
                    column.IsAutoIncrement
                        ? $"Column '{column.ColumnName}' cannot have 0 as the step of its numbers."
                        : $"Column '{column.ColumnName}' has a start or a step, but it is not auto-incremented.",
                    nameof(column)
                );
            }

            column = column.Copy();
            (column.AutoIncrementStart, column.AutoIncrementStep) = GetSupportedAutoIncrement(
                column.AutoIncrementStart,
                column.AutoIncrementStep
            );
        }

        if (column.GetGeneratedExpression(ProviderType) is null)
        {
            return Task.FromResult(column);
        }

        if (column.IsAutoIncrement || !string.IsNullOrWhiteSpace(column.GetDefaultExpression(ProviderType)))
        {
            throw new ArgumentException(
                $"Column '{column.ColumnName}' is generated, so it cannot have a default or be auto-incremented.",
                nameof(column)
            );
        }

        return Task.FromResult(column);
    }

    /// <inheritdoc/>
    public virtual async Task<bool?> IsSameGeneratedColumnAsync(
        IDbConnection db,
        DmColumn declared,
        DmColumn stored,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(declared);
        ArgumentNullException.ThrowIfNull(stored);

        var expression = declared.GetGeneratedExpression(ProviderType);
        var storedExpression = stored.GetGeneratedExpression(ProviderType);
        if (expression is null || storedExpression is null)
        {
            return expression == storedExpression;
        }

        // One that is stored although the model does not ask for it reads the same values
        if (declared.IsStored && !stored.IsStored)
        {
            return false;
        }

        // First, because a stored expression can have text that DapperMatic does not accept in a declared one
        if (SqlExpressionText.StripParentheses(expression) == storedExpression)
        {
            return true;
        }

        ValidateExpression(expression);
        return await HasSameGeneratedExpressionAsync(db, expression, stored, tx, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether the database would write an expression in the way that it wrote the one of a generated column.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="expression">The declared expression.</param>
    /// <param name="stored">The column in the database.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether it would, or null if the database does not let DapperMatic find out.</returns>
    protected virtual Task<bool?> HasSameGeneratedExpressionAsync(
        IDbConnection db,
        string expression,
        DmColumn stored,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.FromResult<bool?>(false);

    /// <summary>
    /// Gets what a column has that DapperMatic does not read, and that dropping it, or the constraints and indexes that use it,
    /// would lose.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column in the database.</param>
    /// <param name="isDropped">Whether the column itself is dropped too, and not only the constraints and indexes that use it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A description of each feature.</returns>
    protected virtual Task<List<string>> GetOtherColumnFeaturesAsync(
        IDbConnection db,
        DmColumn column,
        bool isDropped,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    ) => Task.FromResult<List<string>>([]);

    /// <summary>
    /// Refuses another expression for a column in a foreign key, where the database would not compare the new values with the
    /// other table.
    /// </summary>
    /// <param name="table">The table in the database.</param>
    /// <param name="columnName">The name of the generated column.</param>
    protected static void RequireNoForeignKey(DmTable table, string columnName)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (
            table.ForeignKeyConstraints.Find(fk =>
                fk.SourceColumns.Exists(c => c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase))
            ) is
            { } foreignKey
        )
        {
            throw new ChangeRefusedException(
                $"The database does not check the foreign key '{foreignKey.ConstraintName}' when column '{columnName}' gets "
                    + "another expression. Drop the foreign key first, and create it again afterwards."
            );
        }
    }

    /// <summary>
    /// Gives a generated column another expression. Without a statement for that, the column is dropped and added again,
    /// with the constraints and indexes that use it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table in the database.</param>
    /// <param name="existing">The column in the database.</param>
    /// <param name="column">The column with the new expression.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected virtual async Task ReplaceGeneratedColumnAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        DmColumn column,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        var (schemaName, tableName) = (table.SchemaName, table.TableName);
        var dbVersion = await GetDatabaseVersionAsync(db, tx, cancellationToken).ConfigureAwait(false);

        // Only the column itself. The rest comes back with the names that it has.
        var plain = column.Copy();
        plain.IsUnique = plain.IsIndexed = plain.IsForeignKey = false;
        plain.CheckExpression = null;
        var definition = SqlInlineColumnDefinition(table, plain, new DmTable(schemaName, tableName), dbVersion);

        await WithoutDependentsAsync(
                db,
                table,
                existing,
                isDropped: true,
                async own =>
                {
                    await ExecuteAsync(
                            db,
                            SqlDropColumn(schemaName, tableName, existing.ColumnName),
                            tx: own,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    await ExecuteAsync(
                            db,
                            SqlAddColumn(schemaName, tableName, definition),
                            tx: own,
                            cancellationToken: cancellationToken
                        )
                        .ConfigureAwait(false);
                    await CreateCommentsAsync(db, schemaName, tableName, null, [existing], own, cancellationToken)
                        .ConfigureAwait(false);
                },
                tx,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Changes a column that the database does not change while something uses it. The constraints and indexes that use it are
    /// dropped first, and created again afterwards.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="table">The table in the database.</param>
    /// <param name="existing">The column in the database.</param>
    /// <param name="isDropped">Whether the change drops the column itself.</param>
    /// <param name="change">Changes the column. It receives the transaction.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ChangeRefusedException">DapperMatic could not create something again.</exception>
    protected async Task WithoutDependentsAsync(
        IDbConnection db,
        DmTable table,
        DmColumn existing,
        bool isDropped,
        Func<IDbTransaction?, Task> change,
        IDbTransaction? tx,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(existing);
        var (schemaName, tableName, name) = (table.SchemaName, table.TableName, existing.ColumnName);
        bool Uses(IEnumerable<DmOrderedColumn> columns) =>
            columns.Any(c => c.ColumnName.Equals(name, StringComparison.OrdinalIgnoreCase));

        var uniques = table.UniqueConstraints.FindAll(uc => Uses(uc.Columns));
        var checks = table.CheckConstraints.FindAll(cc =>
            name.Equals(cc.ColumnName, StringComparison.OrdinalIgnoreCase) || SqlExpressionText.Mentions(cc.Expression, name)
        );
        var foreignKeys = table.ForeignKeyConstraints.FindAll(fk => Uses(fk.SourceColumns));
        var indexes = table.Indexes.FindAll(ix =>
            ix.Uses(name)
            && !uniques.Exists(uc => uc.ConstraintName.Equals(ix.IndexName, StringComparison.OrdinalIgnoreCase))
        );

        var other = await GetOtherColumnFeaturesAsync(db, existing, isDropped, tx, cancellationToken).ConfigureAwait(false);
        other.AddRange(
            indexes.Where(ix => ix.OtherFeatures is not null).Select(ix => $"index '{ix.IndexName}' with {ix.OtherFeatures}")
        );
        if (table.PrimaryKeyConstraint is { } key && Uses(key.Columns))
        {
            other.Add($"primary key '{key.ConstraintName}'");
        }

        if (other.Count > 0)
        {
            throw new ChangeRefusedException(
                $"{(isDropped ? $"Column '{name}'" : $"What uses column '{name}'")} of table '{tableName}' must be dropped and "
                    + $"added again to change it, and DapperMatic cannot add this again: {string.Join(", ", other)}."
            );
        }

        await InTransactionAsync(
                db,
                tx,
                async own =>
                {
                    foreach (var foreignKey in foreignKeys)
                    {
                        await DropForeignKeyConstraintIfExistsAsync(
                                db,
                                schemaName,
                                tableName,
                                foreignKey.ConstraintName,
                                own,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }

                    foreach (var check in checks)
                    {
                        await DropCheckConstraintIfExistsAsync(
                                db,
                                schemaName,
                                tableName,
                                check.ConstraintName,
                                own,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }

                    foreach (var index in indexes)
                    {
                        await DropOnlyIndexIfExistsAsync(
                                db,
                                schemaName,
                                tableName,
                                index.IndexName,
                                own,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }

                    foreach (var unique in uniques)
                    {
                        await DropUniqueConstraintIfExistsAsync(
                                db,
                                schemaName,
                                tableName,
                                unique.ConstraintName,
                                own,
                                cancellationToken
                            )
                            .ConfigureAwait(false);
                    }

                    await change(own).ConfigureAwait(false);

                    foreach (var unique in uniques)
                    {
                        await CreateUniqueConstraintIfNotExistsAsync(db, unique, own, cancellationToken)
                            .ConfigureAwait(false);
                    }

                    foreach (var check in checks)
                    {
                        await CreateCheckConstraintIfNotExistsAsync(db, check, own, cancellationToken).ConfigureAwait(false);
                    }

                    foreach (var foreignKey in foreignKeys)
                    {
                        await CreateForeignKeyConstraintIfNotExistsAsync(db, foreignKey, own, cancellationToken)
                            .ConfigureAwait(false);
                    }

                    foreach (var index in indexes)
                    {
                        await CreateIndexIfNotExistsAsync(db, index, own, cancellationToken).ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
    }
}
