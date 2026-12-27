namespace MJCZone.DapperMatic.TypeMapping;

/// <summary>
/// Configuration options for DapperMatic type mapping and query compatibility.
/// Controls which Dapper type handlers are registered, and how values are sent and stored.
/// </summary>
public class DapperMaticMappingOptions
{
    /// <summary>
    /// Gets or sets how to handle type handler registration when handler already exists.
    /// Default: SkipIfExists (don't override user's custom handlers)
    /// </summary>
    public TypeHandlerPrecedence HandlerPrecedence { get; set; } = TypeHandlerPrecedence.SkipIfExists;

    /// <summary>
    /// Gets or sets a value indicating whether to support modern C# records with parameterized constructors.
    /// Default: true (enables record support)
    /// </summary>
    public bool EnableRecordSupport { get; set; } = true;

    /// <summary>
    /// Gets or sets the options used for values stored as JSON: collections, dictionaries, JSON document nodes and
    /// objects of the application's own types. Default: <see cref="System.Text.Json.JsonSerializer"/>'s defaults.
    /// </summary>
    /// <remarks>
    /// Keep the default encoder where JSON columns are not Unicode, such as the <c>varchar(max)</c> columns that
    /// version 0.2.0 and earlier created on SQL Server: it escapes every non-ASCII character, which an encoder such as
    /// <c>UnsafeRelaxedJsonEscaping</c> would write as it is and the column could lose.
    /// </remarks>
    public System.Text.Json.JsonSerializerOptions? JsonSerializerOptions { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether collections of simple values, such as <c>string[]</c>,
    /// <c>List&lt;int&gt;</c> or <c>HashSet&lt;Guid&gt;</c>, are stored as JSON. Default: false.
    /// </summary>
    /// <remarks>
    /// Dapper uses one handler per type for every parameter, and a handler stops it expanding a collection for
    /// <c>WHERE id IN @ids</c>. So by default these collections keep Dapper's own behaviour: they expand for
    /// <c>IN</c>, and PostgreSQL stores arrays natively and accepts them for <c>= ANY(@ids)</c>. Turn this on to
    /// store them as JSON columns on every provider, at the cost of <c>IN</c> lists of those types; or register
    /// only the types needed with <see cref="DapperMaticTypeMapping.RegisterJsonTypes"/>. Collections of objects,
    /// and dictionaries, are always stored as JSON.
    /// </remarks>
    public bool StoreSimpleCollectionsAsJson { get; set; }

    /// <summary>
    /// Gets or sets whether <see cref="DateTime"/> parameters are sent to SQL Server as <c>datetime2</c>, the type DDL
    /// gives <see cref="DateTime"/> columns. Default: null, which means yes when the application has a SQL Server
    /// driver and does not have MySql.Data.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Dapper on its own sends <c>datetime</c>, which rounds the time to about 3 milliseconds and refuses years
    /// before 1753, so a value read from a <c>datetime2</c> column no longer equals the column when it is sent
    /// back. The reverse holds too: set this to false for a database whose columns are <c>datetime</c>, as version
    /// 0.2.0 and earlier created them, if queries compare such a column for equality with a value read from it.
    /// </para>
    /// <para>
    /// In an application that has Npgsql, MySql.Data or System.Data.SQLite as well, this takes a Dapper type handler,
    /// which Dapper does not call for the values of an <c>IN</c> list. On SQL Server such a list then does not match
    /// <c>datetime2</c> columns and does not use an index on <c>datetime</c> ones; with MySql.Data a list of dates
    /// finds nothing at all, which is why the default leaves applications that have that driver alone.
    /// </para>
    /// <para>
    /// Without those three, <c>datetime2</c> is set on every connection in the process, which the other drivers for
    /// the databases DapperMatic supports accept. Set this to false if the application also uses a driver for another
    /// database, such as Oracle, that does not.
    /// </para>
    /// </remarks>
    public bool? SendDateTimeAsDateTime2 { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to look through the entry assembly, and the application assemblies
    /// it references, for model property types that need a handler, such as <c>List&lt;OrderLine&gt;</c>.
    /// Default: true.
    /// </summary>
    /// <remarks>
    /// Dapper picks a parameter's handler from the property's declared type and never asks before writing, so a
    /// handler for a type of the application's own must exist before the first insert. Models are also registered
    /// when <see cref="Models.DmTableFactory"/> builds them and the first time Dapper reads one; types it cannot
    /// find can be registered with <see cref="DapperMaticTypeMapping.RegisterModels"/>.
    /// </remarks>
    public bool ScanEntryAssembly { get; set; } = true;
}

/// <summary>
/// Defines how type handler registration should handle conflicts with existing handlers.
/// </summary>
public enum TypeHandlerPrecedence
{
    /// <summary>
    /// Skip registration if handler already exists (don't override user's handlers).
    /// This is the safest option that respects user customizations.
    /// </summary>
    SkipIfExists,

    /// <summary>
    /// Override existing handlers (DapperMatic handlers take precedence).
    /// Use this if you want DapperMatic handlers to always be used.
    /// </summary>
    OverrideExisting,

    /// <summary>
    /// Throw exception if handler already exists (fail fast on conflicts).
    /// Use this during development to detect handler conflicts early.
    /// </summary>
    ThrowIfExists,
}
