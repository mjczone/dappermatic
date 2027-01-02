using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <inheritdoc/>
    public virtual void RequireSupportedName(string kind, string? name, string? tableName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var unsupported = name.Where(c => !c.IsAlphaNumeric() && c != '_').Distinct().ToList();
        if (unsupported.Count == 0)
        {
            return;
        }

        var place = tableName is null ? string.Empty : $" on table '{tableName}'";
        var cleaned = NormalizeName(name.ToAlphaNumeric("_")).Trim('_');
        var hint = cleaned.Length == 0 ? string.Empty : $" Earlier versions created it as '{cleaned}'.";
        throw new ArgumentException(
            $"DapperMatic does not support the {kind} name '{name}'{place}, because it contains"
                + $" {string.Join(", ", unsupported.Select(c => $"'{c}'"))}."
                + $" Use only the letters a to z, digits and underscores.{hint}",
            nameof(name)
        );
    }

    /// <inheritdoc/>
    public virtual void RequireSupportedNames(DmTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        RequireSupportedNames(table.SchemaName, table.TableName, columnNames: table.Columns.Select(c => c.ColumnName));

        if (table.PrimaryKeyConstraint is { } primaryKey)
        {
            Require("primary key", primaryKey.ConstraintName, primaryKey.Columns.Select(c => c.ColumnName));
        }

        foreach (var check in table.CheckConstraints)
        {
            Require("check constraint", check.ConstraintName);
        }

        foreach (var defaultConstraint in table.DefaultConstraints)
        {
            Require("default constraint", defaultConstraint.ConstraintName, [defaultConstraint.ColumnName]);
        }

        foreach (var unique in table.UniqueConstraints)
        {
            Require("unique constraint", unique.ConstraintName, unique.Columns.Select(c => c.ColumnName));
        }

        foreach (var index in table.Indexes)
        {
            // A key such as (id) or lower(email) is resolved, and then checked, when the index is created
            var keys = index.Columns.Where(DmOrderedColumn.CanBeExpression).Select(c => c.ColumnName);
            Require("index", index.IndexName, GetColumnNames(index).Except(keys));
        }

        foreach (var foreignKey in table.ForeignKeyConstraints)
        {
            Require("foreign key", foreignKey.ConstraintName, foreignKey.SourceColumns.Select(c => c.ColumnName));
            RequireSupportedNames(
                foreignKey.ReferencedSchemaName,
                foreignKey.ReferencedTableName,
                columnNames: foreignKey.ReferencedColumns.Select(c => c.ColumnName)
            );
        }

        foreach (var column in table.Columns.Where(c => c.IsForeignKey))
        {
            RequireSupportedNames(
                column.ReferencedSchemaName,
                column.ReferencedTableName,
                columnNames: [column.ReferencedColumnName]
            );
        }

        void Require(string kind, string? name, IEnumerable<string?>? columnNames = null) =>
            RequireSupportedNames(table.SchemaName, table.TableName, kind, name, columnNames);
    }

    /// <summary>
    /// Throws when DapperMatic cannot create something on a table because of characters in a name.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The table.</param>
    /// <param name="kind">What is created, such as <c>index</c>.</param>
    /// <param name="name">The name of what is created.</param>
    /// <param name="columnNames">The columns that it uses.</param>
    protected void RequireSupportedNames(
        string? schemaName,
        string? tableName,
        string kind = "table",
        string? name = null,
        IEnumerable<string?>? columnNames = null
    )
    {
        if (SupportsSchemas)
        {
            RequireSupportedName("schema", schemaName);
        }

        RequireSupportedName("table", tableName);
        RequireSupportedName(kind, name, tableName);
        foreach (var columnName in columnNames ?? [])
        {
            RequireSupportedName("column", columnName, tableName);
        }
    }

    /// <summary>
    /// Gets the columns that an index names. The columns inside its expressions and its condition are not included.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The names of the columns.</returns>
    protected static IEnumerable<string> GetColumnNames(DmIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        return index.Columns.Where(c => c.Expression is null).Select(c => c.ColumnName).Concat(index.IncludedColumns);
    }
}
