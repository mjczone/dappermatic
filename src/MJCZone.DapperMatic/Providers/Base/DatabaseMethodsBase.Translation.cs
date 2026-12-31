using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base.Expressions;

namespace MJCZone.DapperMatic.Providers.Base;

public abstract partial class DatabaseMethodsBase
{
    /// <summary>
    /// Gets a value indicating whether any version of the database supports conditions on indexes.
    /// </summary>
    protected internal virtual bool HasIndexConditions => true;

    /// <summary>
    /// Gets a value indicating whether any version of the database supports expressions as keys of indexes.
    /// </summary>
    protected internal virtual bool HasIndexExpressions => true;

    /// <summary>
    /// Gets a value indicating whether any version of the database supports included columns in indexes.
    /// </summary>
    protected internal virtual bool HasIncludedColumns => true;

    /// <summary>
    /// Gets a value indicating whether the database has types for texts without Unicode.
    /// </summary>
    protected internal virtual bool HasTextWithoutUnicode => false;

    /// <summary>
    /// Gets a value indicating whether a generated column can use another generated column.
    /// </summary>
    protected internal virtual bool AllowsGeneratedInGenerated => true;

    /// <summary>
    /// Gets a value indicating whether a unique constraint allows only one row with NULL.
    /// </summary>
    protected internal virtual bool HasOneNullInUnique => false;

    /// <summary>
    /// Gets the longest name that the database keeps, or null if there is no limit.
    /// </summary>
    protected internal virtual int? MaxNameLength => null;

    /// <summary>
    /// Gets the longest limit that a text column can have, or null if any will do.
    /// </summary>
    protected internal virtual int? MaxTextLength => null;

    /// <summary>
    /// Creates what reads the SQL of this database, to translate it for another one.
    /// </summary>
    /// <param name="columns">The columns of the table.</param>
    /// <returns>The reader, or null if DapperMatic cannot translate the SQL of this database.</returns>
    internal virtual SqlExpressionReader? CreateExpressionReader(IReadOnlyList<DmColumn> columns) => null;

    /// <summary>
    /// Creates what writes the SQL of this database, to translate it from another one.
    /// </summary>
    /// <returns>The writer, or null if DapperMatic cannot translate to the SQL of this database.</returns>
    internal virtual SqlExpressionWriter? CreateExpressionWriter() => null;

    /// <summary>
    /// Determines whether a column of a type can be in a key or an index.
    /// </summary>
    /// <param name="columnType">The type.</param>
    /// <returns><c>true</c> if it can; otherwise, <c>false</c>.</returns>
    internal virtual bool CanBeInKey(string columnType) => true;

    /// <summary>
    /// Describes why the columns of a key are too long together.
    /// </summary>
    /// <param name="columnTypes">The types of the columns.</param>
    /// <returns>The reason, or null if they are not.</returns>
    internal virtual string? DescribeLongKey(IEnumerable<string> columnTypes) => null;

    /// <summary>
    /// Describes what a type does in this database that no other database does.
    /// </summary>
    /// <param name="columnType">The type.</param>
    /// <returns>The description, or null if there is nothing of the kind.</returns>
    internal virtual string? DescribeOwnBehavior(string columnType) => null;

    /// <summary>
    /// Gets the action of a foreign key that does the same in this database.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The action that this database has.</returns>
    internal virtual DmForeignKeyAction GetSupportedAction(DmForeignKeyAction action) => action;

    /// <summary>
    /// Determines whether a schema is the default one of this database.
    /// </summary>
    /// <param name="schemaName">The name of the schema.</param>
    /// <returns><c>true</c> if it is; otherwise, <c>false</c>.</returns>
    internal bool IsDefaultSchema(string? schemaName) =>
        SupportsSchemas && DefaultSchema.Equals(schemaName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether DapperMatic knows a type of this database.
    /// </summary>
    /// <param name="columnType">The type, possibly with a length or a precision.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    internal bool KnowsType(string columnType) =>
        ProviderTypeMap.TryGetDotnetTypeDescriptorMatchingFullSqlTypeName(columnType, out var descriptor)
        && descriptor?.DotnetType is { } type
        && type != typeof(object);

    /// <summary>
    /// Gets the type that a column gets in this database.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>The type.</returns>
    internal string GetColumnType(DmColumn column) => SqlColumnType(column, new Version(int.MaxValue, 0));
}
