using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using MJCZone.DapperMatic.DataAnnotations;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An enum type of PostgreSQL. A column with this type can have only the values of the enum.
/// </summary>
public sealed class DmPostgreSqlEnum : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlEnum"/> class.
    /// </summary>
    /// <param name="enumName">The name of the type.</param>
    /// <param name="labels">The values, in the order in which PostgreSQL sorts them.</param>
    /// <param name="schemaName">The schema of the type. Null is the schema of the table that uses it, or else the default schema.</param>
    /// <param name="hasCasts">Whether to create the casts that Dapper needs to write the values.</param>
    /// <param name="previousNames">The names the type has had before, most recent first.</param>
    public DmPostgreSqlEnum(
        string enumName,
        IEnumerable<string> labels,
        string? schemaName = null,
        bool hasCasts = true,
        IEnumerable<string>? previousNames = null
    )
        : this(enumName, labels.Select(l => new DmPostgreSqlEnumValue(l)), schemaName, hasCasts, null, previousNames) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlEnum"/> class.
    /// </summary>
    /// <param name="enumName">The name of the type.</param>
    /// <param name="values">The values, in the order in which PostgreSQL sorts them.</param>
    /// <param name="schemaName">The schema of the type. Null is the schema of the table that uses it, or else the default schema.</param>
    /// <param name="hasCasts">Whether to create the casts that Dapper needs to write the values.</param>
    /// <param name="numberType">The type of the numbers of the values: <c>smallint</c>, <c>integer</c> or <c>bigint</c>. Null when they have none.</param>
    /// <param name="previousNames">The names the type has had before, most recent first.</param>
    [OverloadResolutionPriority(1)]
    public DmPostgreSqlEnum(
        string enumName,
        IEnumerable<DmPostgreSqlEnumValue> values,
        string? schemaName = null,
        bool hasCasts = true,
        string? numberType = null,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(enumName);
        ArgumentNullException.ThrowIfNull(values);
        Name = DmPostgreSqlDomain.RequireShortName("enum", enumName);
        SchemaName = string.IsNullOrWhiteSpace(schemaName) ? null : schemaName.Trim();
        Values = [.. values];
        HasCasts = hasCasts;
        NumberType = numberType;
        PreviousNames = [.. previousNames ?? []];

        if (Values.GroupBy(v => v.Label, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"The enum '{Name}' has the value '{twice.Key}' more than once.", nameof(values));
        }

        if (Values.Where(v => v.Number is not null).GroupBy(v => v.Number).FirstOrDefault(g => g.Count() > 1) is { } same)
        {
            throw new ArgumentException(
                $"The enum '{Name}' has the same number for {string.Join(" and ", same)}.",
                nameof(values)
            );
        }

        if (numberType is not null and not "smallint" and not "integer" and not "bigint")
        {
            throw new ArgumentException($"'{numberType}' is not smallint, integer or bigint.", nameof(numberType));
        }
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "enum";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the schema of the type. Null is the schema of the table that uses it, or else the default schema.
    /// </summary>
    public string? SchemaName { get; }

    /// <summary>
    /// Gets the values, in the order in which PostgreSQL sorts them.
    /// </summary>
    public IReadOnlyList<DmPostgreSqlEnumValue> Values { get; }

    /// <summary>
    /// Gets a value indicating whether the type has the casts that Dapper needs to write the values: from text, and from
    /// numbers if the values have them.
    /// </summary>
    public bool HasCasts { get; }

    /// <summary>
    /// Gets the type of the numbers of the values: <c>smallint</c>, <c>integer</c> or <c>bigint</c>. Null when they have none.
    /// </summary>
    public string? NumberType { get; }

    /// <summary>
    /// Gets the names the type has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <summary>
    /// Gets the function that casts numbers to the stored type, with its schema and in quotes.
    /// </summary>
    internal string? NumberFunction { get; init; }

    /// <summary>
    /// Creates an enum type from a .NET enum. The values have the names of its members, because Dapper reads them that way, and
    /// the order of its numbers.
    /// </summary>
    /// <typeparam name="TEnum">The .NET enum.</typeparam>
    /// <param name="enumName">The name of the type. Null is the one in <c>[DmPostgreSqlEnum]</c>.</param>
    /// <returns>The enum type.</returns>
    public static DmPostgreSqlEnum FromType<TEnum>(string? enumName = null)
        where TEnum : struct, Enum
    {
        var attribute = typeof(TEnum).GetCustomAttribute<DmPostgreSqlEnumAttribute>();
        return FromType(
            typeof(TEnum),
            enumName
                ?? attribute?.EnumName
                ?? throw new ArgumentException(
                    $"The enum {typeof(TEnum).Name} has no [DmPostgreSqlEnum], so give the name of the type.",
                    nameof(enumName)
                ),
            attribute?.SchemaName,
            attribute?.HasCasts ?? true,
            attribute?.PreviousNames
        );
    }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("schema", SchemaName),
            new("casts", HasCasts ? NumberType ?? "text" : null),
            .. Values.Select(v => new KeyValuePair<string, string?>(
                "value",
                $"{v.Label}={v.Number?.ToString(CultureInfo.InvariantCulture)}"
            )),
            .. Values.SelectMany(v =>
                v.PreviousNames.Select(p => new KeyValuePair<string, string?>($"previous {v.Label}", p))
            ),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];

    /// <inheritdoc/>
    internal override IEnumerable<string> GetSharedRenames() =>
        [
            .. PreviousNames.Select(p => $"{this} has replaced '{p}'"),
            .. Values.SelectMany(v => v.PreviousNames.Select(p => $"{this} has '{v.Label}' in place of '{p}'")),
        ];

    /// <summary>
    /// Creates an enum type from a .NET enum.
    /// </summary>
    /// <param name="type">The .NET enum.</param>
    /// <param name="enumName">The name of the type.</param>
    /// <param name="schemaName">The schema of the type.</param>
    /// <param name="hasCasts">Whether to create the casts that Dapper needs.</param>
    /// <param name="previousNames">The names the type has had before.</param>
    /// <returns>The enum type.</returns>
    internal static DmPostgreSqlEnum FromType(
        Type type,
        string enumName,
        string? schemaName,
        bool hasCasts,
        IEnumerable<string>? previousNames
    )
    {
        if (type.IsDefined(typeof(FlagsAttribute), false))
        {
            throw new ArgumentException(
                $"The enum {type.Name} has [Flags], and a PostgreSQL enum cannot have more than one value at a time.",
                nameof(type)
            );
        }

        var numberType =
            Type.GetTypeCode(Enum.GetUnderlyingType(type)) switch
            {
                TypeCode.Byte or TypeCode.Int16 => "smallint",
                TypeCode.Int32 => "integer",
                TypeCode.Int64 => "bigint",
                _ => throw new ArgumentException(
                    $"The enum {type.Name} has numbers of a type that PostgreSQL does not have. Use int or long instead.",
                    nameof(type)
                ),
            };
        var values = type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => new DmPostgreSqlEnumValue(
                f.Name,
                Convert.ToInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture),
                f.GetCustomAttribute<DmPostgreSqlEnumValueAttribute>()?.PreviousNames
            ))
            .OrderBy(v => v.Number);
        return new DmPostgreSqlEnum(enumName, values, schemaName, hasCasts, numberType, previousNames);
    }
}
