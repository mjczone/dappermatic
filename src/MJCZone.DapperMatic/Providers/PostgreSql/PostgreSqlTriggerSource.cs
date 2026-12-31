using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Providers.PostgreSql;

/// <summary>
/// Writes the body of a trigger as the text of a PL/pgSQL function, and reads it back.
/// </summary>
/// <remarks>The first line notes that DapperMatic wrote the function, and whether it put the block around the body.</remarks>
internal static class PostgreSqlTriggerSource
{
    private const string Whole = "\n-- dapper_matic\n";
    private const string Wrapped = "\n-- dapper_matic: body\nbegin\n";
    private const string End = "\nend\n";

    // PostgreSQL wants a RETURN also where it ignores the value
    private const string EndWithReturn = "\nreturn null; -- dapper_matic\nend\n";

    /// <summary>
    /// Writes the text of the function.
    /// </summary>
    /// <param name="trigger">The trigger, which has a body.</param>
    /// <returns>The text.</returns>
    public static string Write(DmPostgreSqlTrigger trigger)
    {
        var body = trigger.Body!;
        if (IsBlock(body))
        {
            return $"{Whole}{body}\n";
        }

        var needsReturn = trigger.Timing == DmPostgreSqlTriggerTiming.After || trigger.ForEachStatement;
        return Wrapped + body + (needsReturn ? EndWithReturn : End);
    }

    /// <summary>
    /// Reads the body from the text of a function.
    /// </summary>
    /// <param name="source">The text.</param>
    /// <returns>The body, or null when DapperMatic did not write the function.</returns>
    public static string? Read(string source)
    {
        if (source.StartsWith(Wrapped, StringComparison.Ordinal))
        {
            var end = source.EndsWith(EndWithReturn, StringComparison.Ordinal) ? EndWithReturn : End;
            return source.EndsWith(end, StringComparison.Ordinal) ? source[Wrapped.Length..^end.Length] : null;
        }

        return source.StartsWith(Whole, StringComparison.Ordinal) ? source[Whole.Length..].Trim() : null;
    }

    private static bool IsBlock(string body)
    {
        var word = new string([.. body.TakeWhile(char.IsLetter)]);
        return word.Equals("BEGIN", StringComparison.OrdinalIgnoreCase)
            || word.Equals("DECLARE", StringComparison.OrdinalIgnoreCase);
    }
}
