namespace MJCZone.DapperMatic.Models;

/// <summary>
/// Categories for grouping data types.
/// </summary>
public enum DataTypeCategory
{
    /// <summary>Integer numeric types.</summary>
    Integer,

    /// <summary>Decimal/floating point numeric types.</summary>
    Decimal,

    /// <summary>Monetary types.</summary>
    Money,

    /// <summary>Character and string types.</summary>
    Text,

    /// <summary>Date and time types.</summary>
    DateTime,

    /// <summary>Binary data types.</summary>
    Binary,

    /// <summary>Boolean types.</summary>
    Boolean,

    /// <summary>JSON data types.</summary>
    Json,

    /// <summary>XML data types.</summary>
    Xml,

    /// <summary>Spatial/geometry types.</summary>
    Spatial,

    /// <summary>Array types.</summary>
    Array,

    /// <summary>Range types.</summary>
    Range,

    /// <summary>Network types.</summary>
    Network,

    /// <summary>UUID/GUID types.</summary>
    Identifier,

    /// <summary>Other specialized types.</summary>
    Other,

    /// <summary>Custom/user-defined types.</summary>
    Custom,
}
