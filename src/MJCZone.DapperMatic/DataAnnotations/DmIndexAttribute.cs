using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Attribute to define a database index.
/// </summary>
/// <example>
/// Property-level usage (column name inferred from property):
/// <code>
/// public class User
/// {
///     [DmIndex]
///     public string? Email { get; set; }
///
///     [DmIndex(isUnique: true)]
///     public string? UserName { get; set; }
/// }
/// </code>
///
/// Class-level usage (multi-column indexes):
/// <code>
/// [DmIndex(columnNames: new[] { "TenantId", "Email" }, isUnique: true)]
/// public class User
/// {
///     public string? TenantId { get; set; }
///     public string? Email { get; set; }
/// }
/// </code>
///
/// An expression as a key, included columns and a condition. Not every database supports these; see each property:
/// <code>
/// [DmIndex(
///     isUnique: true,
///     columnNames: new[] { "tenant_id", "(lower(email))" },
///     IncludedColumns = new[] { "display_name" },
///     Condition = "deleted_at IS NULL"
/// )]
/// public class User { }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmIndexAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmIndexAttribute"/> class.
    /// </summary>
    /// <param name="isUnique">A value indicating whether the index is unique.</param>
    /// <param name="columnNames">
    /// The keys of the index: names of columns, or SQL expressions such as <c>(lower(email))</c>.
    /// Required when applied to a class. Not used when applied to a property (the property's column name will be used).
    /// <para>
    /// Write an expression in parentheses. DapperMatic also takes a name as an expression when it has a character that
    /// a column name does not have, such as a parenthesis, an operator or a quote.
    /// </para>
    /// <para>
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression, because no other index does the same.
    /// </para>
    /// </param>
    /// <param name="indexName">The name of the index constraint.</param>
    public DmIndexAttribute(bool isUnique = false, string[]? columnNames = null, string? indexName = null)
    {
        IsUnique = isUnique;
        Columns = columnNames;
        IndexName = indexName;
    }

    /// <summary>
    /// Gets the index name.
    /// </summary>
    public string? IndexName { get; }

    /// <summary>
    /// Gets a value indicating whether the index is unique.
    /// </summary>
    public bool IsUnique { get; }

    /// <summary>
    /// Gets the keys of the index: names of columns, or SQL expressions such as <c>(lower(email))</c>.
    /// </summary>
    /// <remarks>
    /// PostgreSQL, SQLite and MySQL 8.0.13 and later support expressions. On SQL Server, MariaDB and earlier versions of
    /// MySQL, DapperMatic does not create an index with an expression, because no other index does the same.
    /// </remarks>
    public string[]? Columns { get; }

    /// <summary>
    /// Gets or sets the columns that the index stores besides its keys, so that a query for them does not have to read the
    /// table.
    /// </summary>
    /// <remarks>
    /// PostgreSQL and SQL Server support this. MySQL, MariaDB and SQLite do not: there, DapperMatic creates the index
    /// without these columns. It finds the same rows.
    /// </remarks>
    public string[]? IncludedColumns { get; set; }

    /// <summary>
    /// Gets or sets the condition that a row must meet to be in the index, such as <c>deleted_at IS NULL</c>.
    /// </summary>
    /// <remarks>
    /// <para>PostgreSQL, SQL Server and SQLite support this. MySQL and MariaDB do not. There:</para>
    /// <list type="bullet">
    /// <item><description>
    /// DapperMatic creates an index that is not unique without the condition. It finds the same rows.
    /// </description></item>
    /// <item><description>
    /// DapperMatic does not create a unique index. Without the condition, it would refuse valid rows.
    /// </description></item>
    /// </list>
    /// </remarks>
    public string? Condition { get; set; }

    /// <summary>
    /// Gets or sets the names this index has had before, most recent first.
    /// </summary>
    /// <remarks>
    /// When the index is missing under its current name but exists under exactly one of these, reconciliation
    /// renames it rather than creating a new one, keeping its data. For example:
    /// <c>PreviousNames = new[] { "ix_users_email" }</c>.
    /// </remarks>
    public string[]? PreviousNames { get; set; }
}
