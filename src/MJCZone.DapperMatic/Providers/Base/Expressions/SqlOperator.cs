namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// An operator with a value on each side.
/// </summary>
internal enum SqlOperator
{
    /// <summary>Adds two numbers.</summary>
    Add,

    /// <summary>Subtracts a number.</summary>
    Subtract,

    /// <summary>Multiplies two numbers.</summary>
    Multiply,

    /// <summary>Divides, and keeps the decimals.</summary>
    Divide,

    /// <summary>Divides two whole numbers, and leaves out the remainder.</summary>
    DivideIntegers,

    /// <summary>Gives the remainder of a division.</summary>
    Modulo,

    /// <summary>Joins two texts. The result is null when one of them is.</summary>
    Concat,

    /// <summary>Is equal to.</summary>
    Equal,

    /// <summary>Is not equal to.</summary>
    NotEqual,

    /// <summary>Is less than.</summary>
    Less,

    /// <summary>Is less than or equal to.</summary>
    LessOrEqual,

    /// <summary>Is greater than.</summary>
    Greater,

    /// <summary>Is greater than or equal to.</summary>
    GreaterOrEqual,

    /// <summary>Matches a pattern with % and _.</summary>
    Like,

    /// <summary>Both conditions are true.</summary>
    And,

    /// <summary>One of the conditions is true.</summary>
    Or,
}
