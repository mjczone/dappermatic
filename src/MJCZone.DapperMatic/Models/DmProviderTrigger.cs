using System.Text.RegularExpressions;

namespace MJCZone.DapperMatic.Models;

/// <summary>
/// What the triggers of all databases have in common. Each database has its own class, such as <c>DmPostgreSqlTrigger</c>, because
/// the same body does not mean the same on another database.
/// </summary>
public abstract partial class DmProviderTrigger : DmProviderElement
{
    private string _name;

    /// <summary>
    /// Initializes a new instance of the <see cref="DmProviderTrigger"/> class.
    /// </summary>
    /// <param name="triggerName">The name of the trigger.</param>
    /// <param name="body">The SQL that the trigger runs, or null when it is not known or somewhere else.</param>
    /// <param name="previousNames">The names that the trigger had before.</param>
    protected DmProviderTrigger(string triggerName, string? body, IEnumerable<string>? previousNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerName);
        _name = triggerName.Trim();
        Body = body;
        PreviousNames = [.. previousNames ?? []];
    }

    /// <inheritdoc/>
    public override string Kind => "trigger";

    /// <inheritdoc/>
    public override string Name => _name;

    /// <summary>
    /// Gets the SQL that the trigger runs, or null when it is not known or somewhere else.
    /// </summary>
    public string? Body { get; }

    /// <summary>
    /// Gets the names that the trigger had before.
    /// </summary>
    public IReadOnlyList<string> PreviousNames { get; }

    /// <summary>
    /// Gets what a stored trigger has that a model cannot describe, or null. Such a trigger is never replaced.
    /// </summary>
    internal string? OtherFeatures { get; init; }

    /// <summary>
    /// Gets the SQL that a stored trigger runs, wherever it is.
    /// </summary>
    internal virtual string? StoredSql => Body;

    /// <inheritdoc/>
    public override IEnumerable<KeyValuePair<string, string?>> GetFacets() =>
        [.. GetFeatures(), .. PreviousNames.Select(p => new KeyValuePair<string, string?>("previous", p))];

    /// <summary>
    /// Gets everything that a declared trigger and the stored one must have in common.
    /// </summary>
    /// <returns>The values, each with the name of what it is.</returns>
    internal abstract IEnumerable<KeyValuePair<string, string?>> GetFeatures();

    /// <summary>
    /// Copies the trigger, with another name.
    /// </summary>
    /// <param name="triggerName">The other name.</param>
    /// <returns>The copy.</returns>
    internal DmProviderTrigger WithName(string triggerName)
    {
        var copy = (DmProviderTrigger)MemberwiseClone();
        copy._name = triggerName;
        return copy;
    }

    /// <summary>
    /// Writes the events of a trigger, separated by commas.
    /// </summary>
    /// <param name="events">The events, which are flags.</param>
    /// <returns>The events, such as <c>INSERT, UPDATE</c>.</returns>
    protected static string Describe(Enum events) => events.ToString().ToUpperInvariant();

    /// <summary>
    /// Writes a body with the line endings that every database keeps, and without white space around it.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="triggerName">The name of the trigger, for the error.</param>
    /// <returns>The normalized text.</returns>
    /// <exception cref="ArgumentException">The body is empty.</exception>
    protected static string Normalize(string? body, string triggerName) =>
        string.IsNullOrWhiteSpace(body)
            ? throw new ArgumentException($"Trigger '{triggerName}' has no body.", nameof(body))
            : body.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    /// <summary>
    /// Ends the last statement of a body with a semicolon, unless the body is one block.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="blockKeywords">The words that a block starts with.</param>
    /// <returns>The text, with its last statement ended.</returns>
    protected static string EndStatement(string body, params string[] blockKeywords)
    {
        ArgumentNullException.ThrowIfNull(body);
        var last = TokenRegex().Matches(body).LastOrDefault(t => !IsComment(t.Value));
        if (last is null || last.Value == ";" || StartsWith(body, blockKeywords))
        {
            return body;
        }

        // A comment can follow the last statement
        var end = last.Index + last.Length;
        return $"{body[..end]};{body[end..]}";
    }

    /// <summary>
    /// Determines whether a body starts with one of the given words.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="keywords">The words.</param>
    /// <returns><c>true</c> if it does; otherwise, <c>false</c>.</returns>
    protected static bool StartsWith(string body, params string[] keywords) =>
        keywords.Any(k =>
            body.StartsWith(k, StringComparison.OrdinalIgnoreCase)
            && (body.Length == k.Length || !(char.IsLetterOrDigit(body[k.Length]) || body[k.Length] == '_'))
        );

    private static bool IsComment(string token) =>
        token.StartsWith("--", StringComparison.Ordinal) || token.StartsWith("/*", StringComparison.Ordinal);

    // A comment, a text or name in quotes, or any other character
    [GeneratedRegex(
        """--[^\n]*|/\*.*?\*/|'(?:[^']|'')*'|"(?:[^"]|"")*"|\S""",
        RegexOptions.Singleline | RegexOptions.CultureInvariant
    )]
    private static partial Regex TokenRegex();
}
