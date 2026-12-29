using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MJCZone.DapperMatic.Migrations.Internal;

/// <summary>
/// Reads and writes the rename history kept in the ledger, as a JSON array.
/// </summary>
/// <remarks>
/// During a deploy where two versions of an application share a database, the older version's model still has
/// the names the newer one renamed away. Reconciling it would create them again, empty, beside the renamed
/// ones. The history lets the migrator recognise that model by its fingerprint and leave the table alone.
/// </remarks>
internal static class RenameHistory
{
    /// <summary>
    /// How many renames and drops are kept per table.
    /// </summary>
    public const int MaxEntries = 20;

    /// <summary>
    /// How many earlier models are kept per table. An instance that is further behind than this is taken for a new model.
    /// </summary>
    public const int MaxModels = 50;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Parses a stored history. Anything unreadable is treated as no history, since the history only ever
    /// prevents work and never causes it.
    /// </summary>
    /// <param name="json">The stored history, or null.</param>
    /// <returns>The entries, oldest first.</returns>
    public static List<RenameHistoryEntry> Parse(string? json)
    {
        var entries = new List<RenameHistoryEntry>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return entries;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return entries;
            }

            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var supersedes =
                    element.TryGetProperty("supersedes", out var s) && s.ValueKind == JsonValueKind.String
                        ? s.GetString()
                        : null;

                var at =
                    element.TryGetProperty("at", out var a)
                    && a.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(
                        a.GetString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                        out var parsed
                    )
                        ? parsed
                        : default;

                if (element.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    entries.Add(RenameHistoryEntry.ForModel(m.GetString()!, at));
                    continue;
                }

                var renames =
                    element.TryGetProperty("renames", out var r) && r.ValueKind == JsonValueKind.Array
                        ? r.EnumerateArray()
                            .Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => x.GetString()!)
                            .ToList()
                        : [];

                var droppedNames =
                    element.TryGetProperty("dropped", out var d) && d.ValueKind == JsonValueKind.Array
                        ? d.EnumerateArray()
                            .Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => x.GetString()!)
                            .ToList()
                        : null;

                // DapperMatic 0.3.1 does not know the "model" entries, and writes them back empty
                if (supersedes is null && renames.Count == 0 && droppedNames is null)
                {
                    continue;
                }

                entries.Add(new RenameHistoryEntry(supersedes, at, renames, droppedNames));
            }
        }
        catch (JsonException)
        {
            entries.Clear();
        }

        return entries;
    }

    /// <summary>
    /// Finds the renames or drops that replaced a model: those that name it as the model before them, and those made any
    /// time after the table had it.
    /// </summary>
    /// <param name="entries">The entries, oldest first. Their order decides, not their times, which come from different machines.</param>
    /// <param name="fingerprint">The model's fingerprint.</param>
    /// <param name="hasAnyOf">Tells whether the model still has one of the given names.</param>
    /// <returns>The most recent such entry, or null when nothing replaced the model.</returns>
    public static RenameHistoryEntry? FindReplacement(
        IReadOnlyList<RenameHistoryEntry> entries,
        string fingerprint,
        Func<IReadOnlyList<string>, bool> hasAnyOf
    )
    {
        RenameHistoryEntry? replacement = null;
        var known = false;
        foreach (var entry in entries)
        {
            if (entry.Fingerprint is not null)
            {
                known |= entry.Fingerprint.Equals(fingerprint, StringComparison.OrdinalIgnoreCase);
                continue;
            }

            known |= string.Equals(entry.Supersedes, fingerprint, StringComparison.OrdinalIgnoreCase);
            if (known && (entry.DroppedNames is null || hasAnyOf(entry.DroppedNames)))
            {
                replacement = entry;
            }
        }

        return replacement;
    }

    /// <summary>
    /// Tells whether the newest entry already replaces every model that a new one would. A table that stays pending can make
    /// the same change on every run, which would push the older entries out.
    /// </summary>
    /// <param name="entries">The entries, oldest first.</param>
    /// <param name="entry">The entry to add.</param>
    /// <returns><c>true</c> if adding the entry changes nothing.</returns>
    public static bool IsCovered(IReadOnlyList<RenameHistoryEntry> entries, RenameHistoryEntry entry) =>
        entries.Count > 0
        && entries[^1] is { Fingerprint: null } last
        && (entry.Supersedes is null || string.Equals(entry.Supersedes, last.Supersedes, StringComparison.OrdinalIgnoreCase))
        && (last.DroppedNames is null || (entry.DroppedNames is { } names && names.All(last.DroppedNames.Contains)));

    /// <summary>
    /// Notes that the table has had a model, unless the history already does.
    /// </summary>
    /// <param name="entries">The entries, oldest first.</param>
    /// <param name="fingerprint">The model's fingerprint.</param>
    /// <returns><c>true</c> if an entry was added.</returns>
    public static bool AddModel(List<RenameHistoryEntry> entries, string fingerprint)
    {
        if (entries.Any(e => IsAbout(e, fingerprint)))
        {
            return false;
        }

        entries.Add(RenameHistoryEntry.ForModel(fingerprint, DateTime.UtcNow));
        return true;
    }

    /// <summary>
    /// Forgets that a model was replaced, because it is the table's current model again.
    /// </summary>
    /// <param name="entries">The entries, oldest first.</param>
    /// <param name="fingerprint">The model's fingerprint.</param>
    public static void RemoveModel(List<RenameHistoryEntry> entries, string fingerprint)
    {
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            if (!IsAbout(entries[i], fingerprint))
            {
                continue;
            }

            if (entries[i].Fingerprint is not null)
            {
                entries.RemoveAt(i);
            }
            else
            {
                // Still replaces the models before this one
                entries[i] = new RenameHistoryEntry(null, entries[i].At, entries[i].Renames, entries[i].DroppedNames);
            }
        }
    }

    /// <summary>
    /// Writes a history for storage, keeping the most recent <see cref="MaxEntries"/> renames and drops and the most recent
    /// <see cref="MaxModels"/> models.
    /// </summary>
    /// <param name="entries">The entries, oldest first.</param>
    /// <returns>The JSON, or null when there are no entries.</returns>
    public static string? Serialize(IReadOnlyCollection<RenameHistoryEntry> entries)
    {
        if (entries.Count == 0)
        {
            return null;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartArray();
            var skipModels = entries.Count(e => e.Fingerprint is not null) - MaxModels;
            var skipReplacements = entries.Count(e => e.Fingerprint is null) - MaxEntries;
            foreach (var entry in entries)
            {
                if (entry.Fingerprint is not null ? skipModels-- > 0 : skipReplacements-- > 0)
                {
                    continue;
                }

                writer.WriteStartObject();
                if (entry.Fingerprint is not null)
                {
                    // Under a name of its own: 0.3.1 takes every "supersedes" for a model that was replaced
                    writer.WriteString("model", entry.Fingerprint);
                    writer.WriteString("at", FormatTime(entry.At));
                    writer.WriteEndObject();
                    continue;
                }
                if (entry.Supersedes is null)
                {
                    writer.WriteNull("supersedes");
                }
                else
                {
                    writer.WriteString("supersedes", entry.Supersedes);
                }

                writer.WriteString("at", FormatTime(entry.At));
                writer.WriteStartArray("renames");
                foreach (var rename in entry.Renames)
                {
                    writer.WriteStringValue(rename);
                }

                writer.WriteEndArray();
                if (entry.DroppedNames is not null)
                {
                    writer.WriteStartArray("dropped");
                    foreach (var name in entry.DroppedNames)
                    {
                        writer.WriteStringValue(name);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string FormatTime(DateTime at) =>
        DateTime.SpecifyKind(at, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private static bool IsAbout(RenameHistoryEntry entry, string fingerprint) =>
        string.Equals(entry.Fingerprint ?? entry.Supersedes, fingerprint, StringComparison.OrdinalIgnoreCase);
}
