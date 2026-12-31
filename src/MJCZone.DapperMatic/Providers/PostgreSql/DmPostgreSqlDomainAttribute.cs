using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a domain: a PostgreSQL type with a check, that several columns can share. The other databases ignore it.
/// </summary>
/// <example>
/// [DmPostgreSqlDomain("email", "text", Check = "VALUE LIKE '%@%'")]
/// public class Customer
/// {
///     [DmColumn(providerDataType: "{postgresql:email}")]
///     public string Email { get; set; }
/// }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmPostgreSqlDomainAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDomainAttribute"/> class.
    /// </summary>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="dataType">The type that it is based on, such as <c>varchar(80)</c>.</param>
    public DmPostgreSqlDomainAttribute(string domainName, string dataType)
    {
        DomainName = domainName;
        DataType = dataType;
    }

    /// <summary>
    /// Gets the name of the domain.
    /// </summary>
    public string DomainName { get; }

    /// <summary>
    /// Gets the type that it is based on.
    /// </summary>
    public string DataType { get; }

    /// <summary>
    /// Gets or sets the condition for the values, which it calls <c>VALUE</c>.
    /// </summary>
    public string? Check { get; set; }

    /// <summary>
    /// Gets or sets the default of the columns that do not have one of their own.
    /// </summary>
    public string? DefaultExpression { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <c>NULL</c> is allowed. The default is <c>true</c>, and then the columns decide.
    /// </summary>
    public bool IsNullable { get; set; } = true;

    /// <summary>
    /// Gets or sets the collation. By default, it is the one of the type.
    /// </summary>
    public string? Collation { get; set; }

    /// <summary>
    /// Gets or sets the schema of the domain. By default, it is in the schema of each table that declares it.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets the names the domain has had before, most recent first. A domain under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [
            new DmPostgreSqlDomain(
                DomainName,
                DataType,
                Check,
                SchemaName,
                DefaultExpression,
                IsNullable,
                Collation,
                PreviousNames
            ),
        ];
}
