using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.DataAnnotations;

/// <summary>
/// Declares a view that shows some of the rows of a MySQL or MariaDB table, which takes the place of a row-level security
/// policy there. The other databases ignore it.
/// </summary>
/// <remarks>
/// The condition is SQL, so it uses the names of columns, not of properties. It cannot read a session variable directly: use
/// a function that returns it. Give the application permissions on the view, and none on the table.
/// </remarks>
/// <example>
/// [DmMySqlFilteredView("my_projects", Where = "organization_id = current_org_id()")]
/// [DmMySqlGrant("app", DmMySqlTablePrivileges.ReadWrite, On = "my_projects")]
/// public class Project { }
/// </example>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DmMySqlFilteredViewAttribute : DmProviderElementAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmMySqlFilteredViewAttribute"/> class.
    /// </summary>
    /// <param name="viewName">The name of the view.</param>
    public DmMySqlFilteredViewAttribute(string viewName)
    {
        ViewName = viewName;
    }

    /// <summary>
    /// Gets the name of the view.
    /// </summary>
    public string ViewName { get; }

    /// <summary>
    /// Gets or sets the condition that decides which rows the view shows.
    /// </summary>
    public string? Where { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a row that is written through the view must meet the condition too. Turn it
    /// off for a view that the database cannot write through, such as one whose condition reads the same table again.
    /// </summary>
    public bool CheckWrites { get; set; } = true;

    /// <summary>
    /// Gets or sets the names this view has had before, most recent first. A view under one of them is renamed.
    /// </summary>
    public string[]? PreviousNames { get; set; }

    /// <inheritdoc/>
    public override IEnumerable<DmProviderElement> CreateElements(string tableName) =>
        [new DmMySqlFilteredView(ViewName, Where ?? string.Empty, CheckWrites, PreviousNames)];
}
