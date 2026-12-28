using System.Diagnostics.CodeAnalysis;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Represents a foreign key constraint in a database.
/// </summary>
[Serializable]
public class DmForeignKeyConstraint : DmConstraint
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmForeignKeyConstraint"/> class.
    /// Used for deserialization.
    /// </summary>
    public DmForeignKeyConstraint()
        : base(string.Empty) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmForeignKeyConstraint"/> class.
    /// Used when schema name and table name are not necessary as when creating a table.
    /// </summary>
    /// <param name="constraintName">The desired name for the new foreign key constraint.</param>
    /// <param name="sourceColumns">An array of DmOrderedColumn objects representing the columns in the source table that are part of the foreign key.</param>
    /// <param name="referencedTableName">The name of the table that is referenced by the foreign key constraint.</param>
    /// <param name="referencedColumns">An array of DmOrderedColumn objects representing the columns in the referenced table that correspond to the source columns.</param>
    /// <param name="onDelete">
    ///     The action to take when a row in the referenced table is deleted. Defaults to <see cref="DmForeignKeyAction.NoAction"/>.
    /// </param>
    /// <param name="onUpdate">
    ///     The action to take when a row in the referenced table is updated. Defaults to <see cref="DmForeignKeyAction.NoAction"/>.
    /// </param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    [SetsRequiredMembers]
    public DmForeignKeyConstraint(
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null
    )
        : this(
            null,
            string.Empty,
            constraintName,
            sourceColumns,
            referencedTableName,
            referencedColumns,
            onDelete,
            onUpdate,
            referencedSchemaName
        ) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmForeignKeyConstraint"/> class.
    /// </summary>
    /// <param name="schemaName">The name of the schema containing the table with the foreign key constraint. Can be null if not specified, indicating the default schema.</param>
    /// <param name="tableName">The name of the table that contains the foreign key constraint.</param>
    /// <param name="constraintName">The desired name for the new foreign key constraint.</param>
    /// <param name="sourceColumns">An array of DmOrderedColumn objects representing the columns in the source table that are part of the foreign key.</param>
    /// <param name="referencedTableName">The name of the table that is referenced by the foreign key constraint.</param>
    /// <param name="referencedColumns">An array of DmOrderedColumn objects representing the columns in the referenced table that correspond to the source columns.</param>
    /// <param name="onDelete">
    ///     The action to take when a row in the referenced table is deleted. Defaults to <see cref="DmForeignKeyAction.NoAction"/>.
    /// </param>
    /// <param name="onUpdate">
    ///     The action to take when a row in the referenced table is updated. Defaults to <see cref="DmForeignKeyAction.NoAction"/>.
    /// </param>
    /// <param name="referencedSchemaName">The schema of the referenced table. Null, the default, is the table's own schema, and an empty string the database's default one. Ignored by databases without schemas.</param>
    [SetsRequiredMembers]
    public DmForeignKeyConstraint(
        string? schemaName,
        string tableName,
        string constraintName,
        DmOrderedColumn[] sourceColumns,
        string referencedTableName,
        DmOrderedColumn[] referencedColumns,
        DmForeignKeyAction onDelete = DmForeignKeyAction.NoAction,
        DmForeignKeyAction onUpdate = DmForeignKeyAction.NoAction,
        string? referencedSchemaName = null
    )
        : base(constraintName)
    {
        if (sourceColumns.Length != referencedColumns.Length)
        {
            throw new ArgumentException("SourceColumns and ReferencedColumns must have the same number of columns.");
        }

        SchemaName = schemaName;
        TableName = tableName;
        SourceColumns = [.. sourceColumns];
        ReferencedSchemaName = referencedSchemaName;
        ReferencedTableName = referencedTableName;
        ReferencedColumns = [.. referencedColumns];
        OnDelete = onDelete;
        OnUpdate = onUpdate;
    }

    /// <summary>
    /// Gets or sets the schema name.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public required string TableName { get; set; }

    /// <summary>
    /// Gets or sets the source columns.
    /// </summary>
    public required List<DmOrderedColumn> SourceColumns { get; set; } = [];

    /// <summary>
    /// Gets or sets the schema of the referenced table.
    /// </summary>
    /// <remarks>
    /// Null means the table's own schema, and an empty string the database's default schema. Databases without schemas
    /// ignore it. On MySQL and MariaDB, a table read from the database has the name of the other database here when the
    /// foreign key references a table in one.
    /// </remarks>
    public string? ReferencedSchemaName { get; set; }

    /// <summary>
    /// Gets or sets the referenced table name.
    /// </summary>
    public required string ReferencedTableName { get; set; }

    /// <summary>
    /// Gets or sets the referenced columns.
    /// </summary>
    public required List<DmOrderedColumn> ReferencedColumns { get; set; } = [];

    /// <summary>
    /// Gets or sets the action on delete.
    /// </summary>
    public DmForeignKeyAction OnDelete { get; set; } = DmForeignKeyAction.NoAction;

    /// <summary>
    /// Gets or sets the action on update.
    /// </summary>
    public DmForeignKeyAction OnUpdate { get; set; } = DmForeignKeyAction.NoAction;

    /// <summary>
    /// Gets the constraint type.
    /// </summary>
    public override DmConstraintType ConstraintType => DmConstraintType.ForeignKey;
}
