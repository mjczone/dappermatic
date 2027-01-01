namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Specifies the action to take on a foreign key constraint.
/// </summary>
[Serializable]
public enum DmForeignKeyAction
{
    /// <summary>
    /// No action will be taken.
    /// </summary>
    NoAction,

    /// <summary>
    /// Delete or update the row from the parent table and automatically delete or update the matching rows in the child table.
    /// </summary>
    Cascade,

    /// <summary>
    /// Reject the delete or update operation for the parent table.
    /// </summary>
    Restrict,

    /// <summary>
    /// Set the foreign key column or columns in the child table to NULL.
    /// </summary>
    SetNull,
}
