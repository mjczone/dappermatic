using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Stores a .NET enum in PostgreSQL as an enum type. The other databases store it as a number.
/// </summary>
/// <example>
/// [DmPostgreSqlEnum("order_status")]
/// public enum OrderStatus { Pending, Shipped }
/// </example>
[AttributeUsage(AttributeTargets.Enum, Inherited = false)]
public sealed class DmPostgreSqlEnumAttribute : DmProviderTypeAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlEnumAttribute"/> class.
    /// </summary>
    /// <param name="enumName">The name of the type in PostgreSQL.</param>
    public DmPostgreSqlEnumAttribute(string enumName)
    {
        EnumName = enumName;
    }

    /// <summary>
    /// Gets the name of the type in PostgreSQL.
    /// </summary>
    public string EnumName { get; }

    /// <summary>
    /// Gets or sets the schema of the type. By default, it is in the schema of each table that uses it.
    /// </summary>
    public string? SchemaName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to create the casts that Dapper needs to write the enum. The default is <c>true</c>.
    /// </summary>
    public bool HasCasts { get; set; } = true;

    /// <summary>
    /// Gets or sets the names the type has had before, most recent first. A type under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string ColumnType => string.IsNullOrWhiteSpace(SchemaName) ? EnumName : $"{SchemaName}.{EnumName}";

    /// <inheritdoc/>
    public override DmProviderElement CreateElement(Type type) =>
        DmPostgreSqlEnum.FromType(type, EnumName, SchemaName, HasCasts, PreviousNames);
}
