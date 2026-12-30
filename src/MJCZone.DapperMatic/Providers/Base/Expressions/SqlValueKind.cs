namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// What an expression gives, as far as it matters for writing it for another database.
/// </summary>
internal enum SqlValueKind
{
    /// <summary>A kind that DapperMatic does not translate, such as an array.</summary>
    Unknown,

    /// <summary>The value NULL, which fits every other kind.</summary>
    Null,

    /// <summary>A whole number.</summary>
    Integer,

    /// <summary>An exact number with decimals.</summary>
    Decimal,

    /// <summary>A floating-point number.</summary>
    Float,

    /// <summary>A stored true or false.</summary>
    Boolean,

    /// <summary>The result of a comparison. SQL Server does not accept it as a value.</summary>
    Condition,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A JSON document.</summary>
    Json,

    /// <summary>A unique identifier.</summary>
    Guid,

    /// <summary>A date without a time.</summary>
    Date,

    /// <summary>A time without a date.</summary>
    Time,

    /// <summary>A date and time.</summary>
    DateTime,

    /// <summary>A date and time with an offset.</summary>
    DateTimeOffset,
}
