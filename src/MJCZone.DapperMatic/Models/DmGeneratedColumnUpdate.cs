namespace MJCZone.DapperMatic.Models;

/// <summary>
/// A generated column in the database that gets another expression, because the model declares another one.
/// </summary>
public sealed class DmGeneratedColumnUpdate
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmGeneratedColumnUpdate"/> class.
    /// </summary>
    /// <param name="columnName">The name of the column.</param>
    /// <param name="expression">The expression that the model declares.</param>
    /// <param name="isStored">Whether the model asks for the values to be stored.</param>
    /// <param name="existingExpression">The expression in the database before the change.</param>
    /// <param name="wasStored">Whether the values are stored before the change.</param>
    public DmGeneratedColumnUpdate(
        string columnName,
        string expression,
        bool isStored,
        string existingExpression,
        bool wasStored
    )
    {
        ColumnName = columnName;
        Expression = expression;
        IsStored = isStored;
        ExistingExpression = existingExpression;
        WasStored = wasStored;
    }

    /// <summary>
    /// Gets the name of the column.
    /// </summary>
    public string ColumnName { get; }

    /// <summary>
    /// Gets the expression that the model declares.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Gets a value indicating whether the model asks for the values to be stored. When it does not, a column whose values are
    /// stored keeps them.
    /// </summary>
    public bool IsStored { get; }

    /// <summary>
    /// Gets the expression that the database has before the change.
    /// </summary>
    public string ExistingExpression { get; }

    /// <summary>
    /// Gets a value indicating whether the values are stored before the change.
    /// </summary>
    public bool WasStored { get; }

    /// <summary>
    /// Returns a description of the change.
    /// </summary>
    /// <returns>A description of the change.</returns>
    public override string ToString() =>
        $"Column '{ColumnName}': {Describe(ExistingExpression, WasStored)} is now {Describe(Expression, IsStored || WasStored)}";

    /// <summary>
    /// Describes how a column is generated.
    /// </summary>
    /// <param name="expression">The expression, or null for an ordinary column.</param>
    /// <param name="isStored">Whether the values are stored.</param>
    /// <returns>The description.</returns>
    internal static string Describe(string? expression, bool isStored) =>
        expression is null ? "an ordinary column" : $"({expression}){(isStored ? " STORED" : string.Empty)}";
}
