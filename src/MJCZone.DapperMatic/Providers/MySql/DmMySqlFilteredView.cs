namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A view that shows some of the rows of a MySQL or MariaDB table. An application that has permissions on the view, and
/// not on the table, reads and writes only those rows.
/// </summary>
public sealed class DmMySqlFilteredView : DmProviderElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlFilteredView"/> class.
    /// </summary>
    /// <param name="viewName">The name of the view.</param>
    /// <param name="where">The condition that decides which rows the view shows.</param>
    /// <param name="checkWrites">Whether a row that is written through the view must meet the condition too.</param>
    /// <param name="previousNames">The names the view has had before, most recent first.</param>
    public DmMySqlFilteredView(
        string viewName,
        string where,
        bool checkWrites = true,
        IEnumerable<string>? previousNames = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        Name = viewName.Trim();
        if (Name.Length > 64)
        {
            throw new ArgumentException($"The view name '{Name}' is longer than 64 characters.", nameof(viewName));
        }

        if (string.IsNullOrWhiteSpace(where))
        {
            throw new ArgumentException($"Filtered view '{Name}' has no condition.", nameof(where));
        }

        Where = where;
        CheckWrites = checkWrites;
        PreviousNames = [.. previousNames ?? []];
    }

    /// <inheritdoc/>
    public override DbProviderType ProviderType => DbProviderType.MySql;

    /// <inheritdoc/>
    public override string Kind => "filtered view";

    /// <inheritdoc/>
    public override string Name { get; }

    /// <summary>
    /// Gets the condition that decides which rows the view shows.
    /// </summary>
    public string Where { get; }

    /// <summary>
    /// Gets a value indicating whether a row that is written through the view must meet the condition too.
    /// </summary>
    public bool CheckWrites { get; }

    /// <summary>
    /// Gets the names the view has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [
            new("where", Where),
            new("check-writes", CheckWrites ? "1" : "0"),
            .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p)),
        ];
}
