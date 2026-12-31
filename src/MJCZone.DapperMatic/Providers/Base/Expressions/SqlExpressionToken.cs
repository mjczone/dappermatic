namespace MJCZone.DapperMatic.Providers.Base.Expressions;

#pragma warning disable SA1313 // The parameters of a record are its properties

/// <summary>
/// A part of an expression.
/// </summary>
/// <param name="Type">What the part is.</param>
/// <param name="Text">The text, without the quotes around a name or a string.</param>
internal readonly record struct SqlExpressionToken(SqlExpressionTokenType Type, string Text)
{
    /// <summary>
    /// Determines whether the part is a word or a symbol without quotes.
    /// </summary>
    /// <param name="text">The word or the symbol.</param>
    /// <returns><c>true</c> if it is; otherwise, <c>false</c>.</returns>
    public bool Is(string text) =>
        Type is SqlExpressionTokenType.Word or SqlExpressionTokenType.Symbol
        && Text.Equals(text, StringComparison.OrdinalIgnoreCase);
}
