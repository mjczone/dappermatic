namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A domain of PostgreSQL: a type with a check, that several columns can share.
/// </summary>
public sealed class DmPostgreSqlDomain : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlDomain"/> class.
    /// </summary>
    /// <param name="domainName">The name of the domain.</param>
    /// <param name="dataType">The type that it is based on, such as <c>varchar(80)</c>.</param>
    /// <param name="check">The condition for the values, which it calls <c>VALUE</c>.</param>
    /// <param name="schemaName">The schema of the domain. Null is the schema of the table that declares it, or else the default schema.</param>
    /// <param name="defaultExpression">The default of the columns that do not have one of their own.</param>
    /// <param name="isNullable">Whether <c>NULL</c> is allowed. If it is, the columns decide.</param>
    /// <param name="collation">The collation. Null is the one of the type.</param>
    /// <param name="previousNames">The names the domain has had before, most recent first.</param>
    public DmPostgreSqlDomain(
        string domainName,
        string dataType,
        string? check = null,
        string? schemaName = null,
        string? defaultExpression = null,
        bool isNullable = true,
        string? collation = null,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domainName);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataType);
        Name = RequireShortName("domain", domainName);
        DataType = dataType.Trim();
        Check = string.IsNullOrWhiteSpace(check) ? null : check.Trim();
        SchemaName = string.IsNullOrWhiteSpace(schemaName) ? null : schemaName.Trim();
        DefaultExpression = string.IsNullOrWhiteSpace(defaultExpression) ? null : defaultExpression.Trim();
        IsNullable = isNullable;
        Collation = string.IsNullOrWhiteSpace(collation) ? null : collation.Trim();
        PreviousNames = [.. previousNames ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "domain";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the type that the domain is based on.
    /// </summary>
    public string DataType { get; }

    /// <summary>
    /// Gets the condition for the values, which it calls <c>VALUE</c>.
    /// </summary>
    public string? Check { get; }

    /// <summary>
    /// Gets the schema of the domain. Null is the schema of the table that declares it, or else the default schema.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the default of the columns that do not have one of their own.
    /// </summary>
    public string? DefaultExpression { get; }

    /// <summary>
    /// Gets a value indicating whether <c>NULL</c> is allowed. If it is, the columns decide.
    /// </summary>
    public bool IsNullable { get; }

    /// <summary>
    /// Gets the collation. Null is the one of the type.
    /// </summary>
    public string? Collation { get; }

    /// <summary>
    /// Gets the names the domain has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <summary>
    /// Gets the names of the checks of the stored domain.
    /// </summary>
    internal IReadOnlyList<string> CheckNames { get; init; } = [];

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("schema", SchemaName),
            new("type", DataType),
            new("check", Check),
            new("default", DefaultExpression),
            new("nullable", IsNullable ? "yes" : "no"),
            new("collation", Collation),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];

    /// <inheritdoc/>
    internal override IEnumerable<string> GetSharedRenames() => PreviousNames.Select(p => $"{this} has replaced '{p}'");

    /// <summary>
    /// Refuses a name that PostgreSQL would cut off, because the type would never be found again under its own name.
    /// </summary>
    /// <param name="kind">The kind of type.</param>
    /// <param name="name">The name.</param>
    /// <returns>The name, without spaces around it.</returns>
    internal static string RequireShortName(string kind, string name)
    {
        name = name.Trim();
        return name.Length <= 63
            ? name
            : throw new ArgumentException($"The {kind} name '{name}' is longer than 63 characters.", nameof(name));
    }
}
