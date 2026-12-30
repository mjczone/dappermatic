using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Attribute to define a database column.
/// </summary>
/// <example>
/// [DmColumn("MyColumn", providerDataType: "nvarchar", length: 50, isNullable: true)]
/// public string? MyProperty { get; set; }
/// </example>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class DmColumnAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmColumnAttribute"/> class representing a column in a database table.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="providerDataType">The data type of the column as defined by the database provider. Can be null if not specified.</param>
    /// <param name="length">The maximum length (in characters) for string or binary data types. Can be null if not specified.</param>
    /// <param name="precision">The total number of digits for numeric data types. Can be null if not specified.</param>
    /// <param name="scale">The number of digits to the right of the decimal point for numeric data types. Can be null if not specified.</param>
    /// <param name="checkExpression">A check constraint expression for the column.</param>
    /// <param name="defaultExpression">A default value expression for the column.</param>
    /// <param name="isNullable">Whether the column allows null values.</param>
    /// <param name="isPrimaryKey">Whether the column is part of the primary key.</param>
    /// <param name="isAutoIncrement">Whether the column is auto-incremented.</param>
    /// <param name="isUnique">Whether the column is unique.</param>
    /// <param name="isUnicode">
    /// True or false to say whether the column holds Unicode text, or null, the default, to leave it to the provider:
    /// SQL Server uses <c>nvarchar</c>, or <c>varchar</c> when this is false. Declared as an object only because an
    /// attribute cannot take a nullable bool; anything but a bool is refused.
    /// </param>
    /// <param name="isIndexed">Whether the column is indexed.</param>
    /// <param name="isForeignKey">Whether the column is a foreign key.</param>
    /// <param name="referencedTableName">The referenced table name if this column is a foreign key.</param>
    /// <param name="referencedColumnName">The referenced column name if this column is a foreign key.</param>
    /// <param name="onDelete">The action to take when a referenced row is deleted.</param>
    /// <param name="onUpdate">The action to take when a referenced row is updated.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="generatedExpression">The expression that the database calculates the column from, for example <c>price * quantity</c>. Null, the default, for an ordinary column.</param>
    /// <param name="isStored">Whether a generated column is stored. The default, false, leaves it to the database, which calculates the column when it is read. PostgreSQL before version 18 always stores it.</param>
    /// <param name="collation">The collation of the column, which decides how the database compares and sorts its text. Collations have other names in each database, for example <c>{sqlserver:Latin1_General_CS_AS,mysql:utf8mb4_bin}</c>. Null, the default, leaves it to the database.</param>
    /// <param name="autoIncrementStart">The first number of an auto-incremented column. The default is 1. MySQL and SQLite cannot start below 1.</param>
    /// <param name="autoIncrementStep">The difference between two numbers of an auto-incremented column. The default is 1. MySQL and SQLite ignore it.</param>
    /// <param name="comment">A text that the database keeps with the column. Null, the default, for none. SQLite ignores it. An empty text removes the comment of an existing column.</param>
    public DmColumnAttribute(
        string? columnName = null,
        string? providerDataType = null,
        int length = 0,
        int precision = -1,
        int scale = -1,
        string? checkExpression = null,
        string? defaultExpression = null,
        bool isNullable = false,
        bool isPrimaryKey = false,
        bool isAutoIncrement = false,
        bool isUnique = false,
        object? isUnicode = null,
        bool isIndexed = false,
        bool isForeignKey = false,
        string? referencedTableName = null,
        string? referencedColumnName = null,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null,
        string? generatedExpression = null,
        bool isStored = false,
        string? collation = null,
        long autoIncrementStart = 1,
        long autoIncrementStep = 1,
        string? comment = null
    )
    {
        ColumnName = columnName;
        ProviderDataType = providerDataType;
        Length = length == 0 ? null : length;
        Precision = precision == -1 ? null : precision;
        Scale = scale == -1 ? null : scale;
        CheckExpression = checkExpression;
        DefaultExpression = defaultExpression;
        IsNullable = isNullable;
        IsPrimaryKey = isPrimaryKey;
        IsAutoIncrement = isAutoIncrement;
        IsUnique = isUnique;
        IsUnicode = isUnicode switch
        {
            null => null,
            bool value => value,
            _ => throw new ArgumentException("isUnicode must be true or false.", nameof(isUnicode)),
        };
        IsIndexed = isIndexed;
        IsForeignKey = isForeignKey;
        ReferencedSchemaName = referencedSchemaName;
        ReferencedTableName = referencedTableName;
        ReferencedColumnName = referencedColumnName;
        OnDelete = onDelete;
        OnUpdate = onUpdate;
        GeneratedExpression = generatedExpression;
        IsStored = isStored;
        Collation = collation;
        AutoIncrementStart = autoIncrementStart == 1 ? null : autoIncrementStart;
        AutoIncrementStep = autoIncrementStep == 1 ? null : autoIncrementStep;
        Comment = comment;
    }

    /// <summary>
    /// Gets the column name.
    /// </summary>
    public string? ColumnName { get; }

    /// <summary>
    /// Gets the provider data type.
    /// Format of provider data types: {mysql:varchar(255),sqlserver:nvarchar(255)}.
    /// </summary>
    public string? ProviderDataType { get; }

    /// <summary>
    /// Gets the length of the column.
    /// </summary>
    public int? Length { get; }

    /// <summary>
    /// Gets the precision of the column.
    /// </summary>
    public int? Precision { get; }

    /// <summary>
    /// Gets the scale of the column.
    /// </summary>
    public int? Scale { get; }

    /// <summary>
    /// Gets the check expression for the column.
    /// </summary>
    public string? CheckExpression { get; }

    /// <summary>
    /// Gets the default expression for the column.
    /// </summary>
    public string? DefaultExpression { get; }

    /// <summary>
    /// Gets the expression that the database calculates the column from, or null for an ordinary column.
    /// </summary>
    public string? GeneratedExpression { get; }

    /// <summary>
    /// Gets a value indicating whether the database stores the values of a generated column.
    /// </summary>
    public bool IsStored { get; }

    /// <summary>
    /// Gets the collation of the column, with a name for each database.
    /// Format: {sqlserver:Latin1_General_CS_AS,mysql:utf8mb4_bin}. One name without a database counts in all of them.
    /// </summary>
    public string? Collation { get; }

    /// <summary>
    /// Gets a value indicating whether the column is nullable.
    /// </summary>
    public bool IsNullable { get; }

    /// <summary>
    /// Gets a value indicating whether the column is a primary key.
    /// </summary>
    public bool IsPrimaryKey { get; }

    /// <summary>
    /// Gets a value indicating whether the column is auto-incremented.
    /// </summary>
    public bool IsAutoIncrement { get; }

    /// <summary>
    /// Gets the first number of an auto-incremented column, or null for 1.
    /// </summary>
    public long? AutoIncrementStart { get; }

    /// <summary>
    /// Gets the difference between two numbers of an auto-incremented column, or null for 1.
    /// </summary>
    public long? AutoIncrementStep { get; }

    /// <summary>
    /// Gets the text that the database keeps with the column.
    /// </summary>
    public string? Comment { get; }

    /// <summary>
    /// Gets a value indicating whether the column is unique.
    /// </summary>
    public bool IsUnique { get; }

    /// <summary>
    /// Gets whether the column holds Unicode text, or null when that is left to the provider.
    /// </summary>
    public bool? IsUnicode { get; }

    /// <summary>
    /// Gets a value indicating whether the column is indexed.
    /// </summary>
    public bool IsIndexed { get; }

    /// <summary>
    /// Gets a value indicating whether the column is a foreign key.
    /// </summary>
    public bool IsForeignKey { get; }

    /// <summary>
    /// Gets the schema of the referenced table, or null when it is not stated.
    /// </summary>
    public string? ReferencedSchemaName { get; }

    /// <summary>
    /// Gets the referenced table name for the foreign key.
    /// </summary>
    public string? ReferencedTableName { get; }

    /// <summary>
    /// Gets the referenced column name for the foreign key.
    /// </summary>
    public string? ReferencedColumnName { get; }

    /// <summary>
    /// Gets the action to perform on delete.
    /// </summary>
    public DmForeignKeyAction OnDelete { get; }

    /// <summary>
    /// Gets the action to perform on update.
    /// </summary>
    public DmForeignKeyAction OnUpdate { get; }

    /// <summary>
    /// Gets or sets the names this column has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// When the column is missing under its current name but exists under exactly one of these, reconciliation
    /// renames it rather than creating a new one, keeping its data. For example:
    /// <c>PreviousNames = new[] { "email" }</c>.
    /// </remarks>
    public string[]? PreviousNames { get; set; }
}
