namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Attribute to define the table name and schema for a class.
/// </summary>
/// <example>
/// [DmTable("dbo", "MyTable")]
/// public class MyTable { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DmTableAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmTableAttribute"/> class.
    /// </summary>
    /// <param name="schemaName">The name of the schema.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="comment">A text that the database keeps with the table. Null, the default, for none. SQLite ignores it. An empty text removes the comment of an existing table.</param>
    public DmTableAttribute(string? schemaName = null, string? tableName = null, string? comment = null)
    {
        SchemaName = schemaName;
        TableName = tableName;
        Comment = comment;
    }

    /// <summary>
    /// Gets the name of the schema.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the name of the table.
    /// </summary>
    public string? TableName { get; }

    /// <summary>
    /// Gets the text that the database keeps with the table.
    /// </summary>
    public string? Comment { get; }

    /// <summary>
    /// Gets or sets the names this table has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// When the table is missing under its current name but exists under exactly one of these, reconciliation
    /// renames it rather than creating a new one, keeping its data. For example:
    /// <c>PreviousNames = new[] { "users" }</c>.
    /// </remarks>
    public string[]? PreviousNames { get; set; }
}
