namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A table or column in the database that gets another comment, because the model declares another one.
/// </summary>
public sealed class DmCommentUpdate
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmCommentUpdate"/> class.
    /// </summary>
    /// <param name="columnName">The name of the column, or null for the table itself.</param>
    /// <param name="comment">The new comment, or null to remove it.</param>
    /// <param name="existingComment">The comment in the database before the change, or null if there is none.</param>
    public DmCommentUpdate(string? columnName, string? comment, string? existingComment)
    {
        ColumnName = columnName;
        Comment = comment;
        ExistingComment = existingComment;
    }

    /// <summary>
    /// Gets the name of the column, or null for the table itself.
    /// </summary>
    public string? ColumnName { get; }

    /// <summary>
    /// Gets the new comment, or null to remove it.
    /// </summary>
    public string? Comment { get; }

    /// <summary>
    /// Gets the comment in the database before the change, or null if there is none.
    /// </summary>
    public string? ExistingComment { get; }

    /// <summary>
    /// Returns a description of the change.
    /// </summary>
    /// <returns>A description of the change.</returns>
    public override string ToString() =>
        $"{(ColumnName is null ? "Table" : $"Column '{ColumnName}'")}: comment {Describe(ExistingComment)} is now {Describe(Comment)}";

    /// <summary>
    /// Describes a comment.
    /// </summary>
    /// <param name="comment">The comment, or null.</param>
    /// <returns>The comment in quotes, or (none).</returns>
    internal static string Describe(string? comment) => comment is null ? "(none)" : $"'{comment}'";
}
