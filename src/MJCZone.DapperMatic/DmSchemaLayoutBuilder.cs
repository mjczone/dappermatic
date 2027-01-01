namespace MJCZone.DapperMatic;

/// <summary>
/// Declares a <see cref="DmSchemaLayout"/>.
/// </summary>
public sealed class DmSchemaLayoutBuilder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DmSchemaLayoutBuilder"/> class.
    /// </summary>
    internal DmSchemaLayoutBuilder() { }

    /// <summary>Gets the shared schema, or null.</summary>
    internal string? Schema { get; private set; }

    /// <summary>Gets the shared models.</summary>
    internal List<Type> Types { get; } = [];

    /// <summary>
    /// Sets the schema the shared models are in.
    /// </summary>
    /// <param name="schemaName">The schema.</param>
    /// <returns>The builder.</returns>
    public DmSchemaLayoutBuilder SharedSchema(string schemaName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        Schema = schemaName;
        return this;
    }

    /// <summary>
    /// Declares a model shared.
    /// </summary>
    /// <typeparam name="T">The model.</typeparam>
    /// <returns>The builder.</returns>
    public DmSchemaLayoutBuilder Shared<T>()
        where T : class => Shared(typeof(T));

    /// <summary>
    /// Declares models shared.
    /// </summary>
    /// <param name="types">The models.</param>
    /// <returns>The builder.</returns>
    public DmSchemaLayoutBuilder Shared(params Type[] types) => Shared((IEnumerable<Type>)types);

    /// <summary>
    /// Declares models shared, such as those an assembly scan found.
    /// </summary>
    /// <param name="types">The models.</param>
    /// <returns>The builder.</returns>
    public DmSchemaLayoutBuilder Shared(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        foreach (var type in types)
        {
            ArgumentNullException.ThrowIfNull(type, nameof(types));
            if (!Types.Contains(type))
            {
                Types.Add(type);
            }
        }

        return this;
    }
}
