namespace MJCZone.DapperMatic.Models;

/// <summary>
/// An index in the database that is replaced, because the model declares another one with the same name.
/// </summary>
public sealed class DmIndexReplacement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmIndexReplacement"/> class.
    /// </summary>
    /// <param name="index">The index that the model declares.</param>
    /// <param name="existing">The index in the database.</param>
    public DmIndexReplacement(DmIndex index, DmIndex existing)
    {
        Index = index;
        Existing = existing;
    }

    /// <summary>
    /// Gets the index that the model declares, without what the database does not support.
    /// </summary>
    public DmIndex Index { get; }

    /// <summary>
    /// Gets the index that the database has before the change.
    /// </summary>
    public DmIndex Existing { get; }

    /// <summary>
    /// Returns a description of the replacement.
    /// </summary>
    /// <returns>A description of the replacement.</returns>
    public override string ToString() => $"Index '{Index.IndexName}': {Existing} is now {Index}";
}
