namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// What a part of an expression is.
/// </summary>
internal enum SqlExpressionTokenType
{
    /// <summary>The end of the expression.</summary>
    End,

    /// <summary>A word without quotes.</summary>
    Word,

    /// <summary>A name in quotes.</summary>
    Name,

    /// <summary>A text in quotes.</summary>
    Text,

    /// <summary>A number without a sign.</summary>
    Number,

    /// <summary>An operator, a comma or a parenthesis.</summary>
    Symbol,
}
