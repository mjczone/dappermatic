namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An exclusion constraint on a PostgreSQL table: no two rows can match on all of its columns, by the operator of each. For
/// example, no two bookings of one room can overlap.
/// </summary>
public sealed class DmPostgreSqlExclusionConstraint : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlExclusionConstraint"/> class.
    /// </summary>
    /// <param name="constraintName">The name of the constraint.</param>
    /// <param name="definition">
    /// What follows <c>EXCLUDE</c> in SQL, such as <c>USING gist (room_id WITH =, during WITH &amp;&amp;)</c>.
    /// </param>
    /// <param name="previousNames">The names the constraint has had before, most recent first.</param>
    public DmPostgreSqlExclusionConstraint(
        string constraintName,
        string definition,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        Name = constraintName.Trim();
        if (Name.Length > 63)
        {
            // PostgreSQL would cut it off, and the constraint would never be found again under its own name
            throw new ArgumentException(
                $"The constraint name '{Name}' is longer than 63 characters.",
                nameof(constraintName)
            );
        }

        if (string.IsNullOrWhiteSpace(definition))
        {
            throw new ArgumentException($"Exclusion constraint '{Name}' has no definition.", nameof(definition));
        }

        Definition = definition.Trim();
        PreviousNames = [.. previousNames ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.PostgreSql;

    /// <inheritdoc/>
    public override string Kind => "exclusion constraint";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets what follows <c>EXCLUDE</c> in SQL.
    /// </summary>
    public string Definition { get; }

    /// <summary>
    /// Gets the names the constraint has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("definition", Definition),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];
}
