using System.Data;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Interfaces;

/// <summary>
/// Provides database column methods for database operations.
/// </summary>
public interface IDatabaseColumnMethods
{
    /// <summary>
    /// Creates a column if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, false otherwise.</returns>
    Task<bool> CreateColumnIfNotExistsAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a column if it does not exist.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="dotnetType">The .NET type of the column.</param>
    /// <param name="providerDataType">The provider-specific data type.</param>
    /// <param name="length">The length of the column.</param>
    /// <param name="precision">The precision of the column.</param>
    /// <param name="scale">The scale of the column.</param>
    /// <param name="checkExpression">The check expression for the column.</param>
    /// <param name="defaultExpression">The default expression for the column.</param>
    /// <param name="isNullable">Whether the column is nullable.</param>
    /// <param name="isPrimaryKey">Whether the column is a primary key.</param>
    /// <param name="isAutoIncrement">Whether the column is auto-incremented.</param>
    /// <param name="isUnique">Whether the column is unique.</param>
    /// <param name="isUnicode">Whether the column holds Unicode text. Null, the default, leaves it to the provider: SQL Server uses nvarchar, or varchar when this is false.</param>
    /// <param name="isIndexed">Whether the column is indexed.</param>
    /// <param name="isForeignKey">Whether the column is a foreign key.</param>
    /// <param name="referencedTableName">The referenced table name for the foreign key.</param>
    /// <param name="referencedColumnName">The referenced column name for the foreign key.</param>
    /// <param name="onDelete">The action to take on delete.</param>
    /// <param name="onUpdate">The action to take on update.</param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    /// <param name="generatedExpression">The expression that the database calculates the column from, for example <c>price * quantity</c>. Null, the default, for an ordinary column.</param>
    /// <param name="isStored">Whether a generated column is stored. The default, false, leaves it to the database, which calculates the column when it is read. PostgreSQL before version 18 always stores it.</param>
    /// <param name="collation">The name of the collation of the column in this database. A collation decides how text is compared and sorted. Null, the default, leaves it to the database.</param>
    /// <param name="autoIncrementStart">The first number of an auto-incremented column. Null, the default, is 1. MySQL and SQLite cannot start below 1.</param>
    /// <param name="autoIncrementStep">The difference between two numbers of an auto-incremented column. Null, the default, is 1. MySQL and SQLite ignore it.</param>
    /// <param name="comment">A text that the database keeps with the column. Null, the default, for none. SQLite ignores it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was created, false otherwise.</returns>
    Task<bool> CreateColumnIfNotExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        Type dotnetType,
        string? providerDataType = null,
        int? length = null,
        int? precision = null,
        int? scale = null,
        string? checkExpression = null,
        string? defaultExpression = null,
        bool isNullable = true,
        bool isPrimaryKey = false,
        bool isAutoIncrement = false,
        bool isUnique = false,
        bool? isUnicode = null,
        bool isIndexed = false,
        bool isForeignKey = false,
        string? referencedTableName = null,
        string? referencedColumnName = null,
        DmForeignKeyAction? onDelete = null,
        DmForeignKeyAction? onUpdate = null,
        string? referencedSchemaName = null,
        string? generatedExpression = null,
        bool isStored = false,
        string? collation = null,
        long? autoIncrementStart = null,
        long? autoIncrementStep = null,
        string? comment = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Checks if a column exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists, false otherwise.</returns>
    Task<bool> DoesColumnExistAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a column definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The column definition, or null if the column does not exist.</returns>
    Task<DmColumn?> GetColumnAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a list of column definitions.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNameFilter">The column name filter.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of column definitions.</returns>
    Task<List<DmColumn>> GetColumnsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? columnNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets a list of column names.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnNameFilter">The column name filter.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A list of column names.</returns>
    Task<List<string>> GetColumnNamesAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string? columnNameFilter = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Drops a column if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was dropped, false otherwise.</returns>
    Task<bool> DropColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Renames a column if it exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="newColumnName">The new column name.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column was renamed, false otherwise.</returns>
    Task<bool> RenameColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string newColumnName,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the data type and nullability of a column if it exists, keeping the rest of its definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="sqlType">The new SQL data type, including any length, precision and scale.</param>
    /// <param name="isNullable">Whether the column allows nulls afterwards.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the given type and nullability, false otherwise.</returns>
    /// <remarks>
    /// The column's collation, default and comment are kept, as is its generated expression on MySQL and
    /// MariaDB. Nothing checks that existing values fit: shortening a column or making it NOT NULL fails on
    /// data that does not fit, and some providers refuse to alter a column that an index, constraint or view
    /// depends on.
    /// </remarks>
    Task<bool> AlterColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string sqlType,
        bool isNullable,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the data type and nullability of a column if it exists to match a column definition, with the
    /// type rendered the same way CREATE TABLE renders it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column definition to match.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the definition's type and nullability, false otherwise.</returns>
    Task<bool> AlterColumnIfExistsAsync(
        IDbConnection db,
        DmColumn column,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the expression of a generated column if the column exists, keeping its type and nullability.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="generatedExpression">The new expression.</param>
    /// <param name="isStored">Whether to store the values. When false, the column stays as it is: stored or not.</param>
    /// <param name="isNullable">Whether the column can be NULL. Null, the default, keeps it as it is. It is used only when the database has to drop the column and add it again.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the expression, false otherwise.</returns>
    /// <remarks>
    /// Where the database cannot change the expression, the column is dropped and added again, with the constraints and
    /// indexes that use it. It is then the last column of the table.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The column is an ordinary one, whose values would be lost.</exception>
    Task<bool> AlterGeneratedColumnIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string generatedExpression,
        bool isStored = false,
        bool? isNullable = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the collation of a column if the column exists, keeping the rest of its definition.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="collation">The name of the new collation in this database.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the collation, false otherwise.</returns>
    /// <remarks>
    /// The database compares all rows again for the indexes and constraints that use the column. It refuses the change when two
    /// rows of a unique one are equal with the new collation. SQL Server drops the indexes and constraints first, and
    /// DapperMatic creates them again.
    /// </remarks>
    Task<bool> AlterColumnCollationIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string collation,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether a column in the database has a declared collation. One collation can have several names.
    /// </summary>
    /// <param name="collation">The declared collation.</param>
    /// <param name="stored">The column, as DapperMatic read it from the database.</param>
    /// <returns><c>true</c> if it has; otherwise, <c>false</c>.</returns>
    bool HasCollation(string collation, DmColumn stored);

    /// <summary>
    /// Determines whether a column in the database numbers its rows as declared. A start or step that is not declared, or that
    /// the database does not keep, is the same.
    /// </summary>
    /// <param name="declared">The declared column.</param>
    /// <param name="stored">The column in the database.</param>
    /// <returns>True if it does.</returns>
    bool HasSameAutoIncrement(DmColumn declared, DmColumn stored);

    /// <summary>
    /// Gets a generated column as this database can have it.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="column">The column.</param>
    /// <param name="existing">The generated column that the database has under this name, or null.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The column itself when the database supports all of it, and for an ordinary column; otherwise, a copy.</returns>
    /// <remarks>
    /// PostgreSQL before version 18 stores every generated column, MariaDB does not accept <c>NOT NULL</c> for one, and SQL
    /// Server decides its type itself.
    /// </remarks>
    /// <exception cref="ArgumentException">The column also has a default or is auto-incremented.</exception>
    Task<DmColumn> GetSupportedColumnAsync(
        IDbConnection db,
        DmColumn column,
        DmColumn? existing = null,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Determines whether a stored generated column is calculated in the same way as a declared one.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="declared">The declared column, as <see cref="GetSupportedColumnAsync"/> returns it.</param>
    /// <param name="stored">The column in the database, with the name that its table has there.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// <c>true</c> if it is, <c>false</c> if it is not, or null if the database does not let DapperMatic compare the
    /// expressions.
    /// </returns>
    Task<bool?> IsSameGeneratedColumnAsync(
        IDbConnection db,
        DmColumn declared,
        DmColumn stored,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Changes the comment of a column if the column exists.
    /// </summary>
    /// <param name="db">The database connection.</param>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="comment">The new comment, or null or an empty text to remove it.</param>
    /// <param name="tx">The transaction to use, or null.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the column exists and now has the comment, otherwise false. Always false on SQLite, which has no comments.</returns>
    Task<bool> AlterColumnCommentIfExistsAsync(
        IDbConnection db,
        string? schemaName,
        string tableName,
        string columnName,
        string? comment,
        IDbTransaction? tx = null,
        CancellationToken cancellationToken = default
    );
}
