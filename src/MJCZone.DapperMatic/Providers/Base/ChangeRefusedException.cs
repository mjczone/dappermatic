using System.Data.Common;

namespace MJCZone.DapperMatic.Providers.Base;

/// <summary>
/// A change that DapperMatic refuses to make, because something in the database would be lost. Reconciliation reports it as
/// one that the database refused.
/// </summary>
internal sealed class ChangeRefusedException : DbException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeRefusedException"/> class.
    /// </summary>
    /// <param name="message">The reason.</param>
    public ChangeRefusedException(string message)
        : base(message) { }
}
