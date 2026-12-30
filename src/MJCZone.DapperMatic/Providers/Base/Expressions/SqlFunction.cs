namespace MJCZone.DapperMatic.Providers.Base.Expressions;

/// <summary>
/// A function that several databases have, often under another name.
/// </summary>
internal enum SqlFunction
{
    /// <summary>The first value that is not null.</summary>
    Coalesce,

    /// <summary>Null when two values are equal, and otherwise the first one.</summary>
    NullIf,

    /// <summary>A text in capitals.</summary>
    Upper,

    /// <summary>A text in small letters.</summary>
    Lower,

    /// <summary>A text without the spaces around it.</summary>
    Trim,

    /// <summary>A text without the spaces before it.</summary>
    TrimStart,

    /// <summary>A text without the spaces after it.</summary>
    TrimEnd,

    /// <summary>The number of characters of a text.</summary>
    Length,

    /// <summary>The number of bytes of a text.</summary>
    ByteLength,

    /// <summary>A part of a text: the text, the first character from 1, and how many characters.</summary>
    Substring,

    /// <summary>A text with a part of it replaced everywhere.</summary>
    Replace,

    /// <summary>A number without its sign.</summary>
    Abs,

    /// <summary>A number rounded to a number of decimals.</summary>
    Round,

    /// <summary>The first whole number that is not lower.</summary>
    Ceiling,

    /// <summary>The first whole number that is not higher.</summary>
    Floor,

    /// <summary>The year of a date.</summary>
    Year,

    /// <summary>The month of a date.</summary>
    Month,

    /// <summary>The day of the month of a date.</summary>
    Day,

    /// <summary>The current date and time.</summary>
    Now,

    /// <summary>The current date and time in UTC.</summary>
    UtcNow,

    /// <summary>The current date.</summary>
    Today,

    /// <summary>The current date in UTC.</summary>
    UtcToday,

    /// <summary>A new unique identifier.</summary>
    NewGuid,
}
