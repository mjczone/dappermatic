namespace MJCZone.DapperMatic.Models;

/// <summary>
/// One value of a PostgreSQL enum type.
/// </summary>
public sealed class DmPostgreSqlEnumValue
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmPostgreSqlEnumValue"/> class.
    /// </summary>
    /// <param name="label">The text of the value. Uppercase and lowercase letters are different.</param>
    /// <param name="number">The number that is cast to the value, or null.</param>
    /// <param name="previousNames">The labels the value has had before, most recent first.</param>
    public DmPostgreSqlEnumValue(string label, long? number = null, IEnumerable<string>? previousNames = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        if (System.Text.Encoding.UTF8.GetByteCount(label) > 63)
        {
            throw new ArgumentException($"The enum value '{label}' is longer than 63 bytes.", nameof(label));
        }

        Label = label;
        Number = number;
        PreviousNames = [.. previousNames ?? []];
    }

    /// <summary>
    /// Gets the text of the value.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets the number that is cast to the value, or null.
    /// </summary>
    public long? Number { get; }

    /// <summary>
    /// Gets the labels the value has had before, most recent first.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <inheritdoc/>
    public override string ToString() => Label;
}
