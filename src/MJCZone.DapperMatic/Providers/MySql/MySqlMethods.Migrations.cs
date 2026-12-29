using System.Data;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Providers.MySql;

public partial class MySqlMethods
{
    /// <inheritdoc/>
    /// <remarks>MySQL commits schema changes implicitly, and a failed statement leaves nothing behind.</remarks>
    protected override bool SurvivesRefusalWithoutSavepoint => true;

    /// <inheritdoc/>
    public override DatabaseMigrationScope CreateMigrationScope(IDbConnection db) => new MySqlMigrationScope(db);

    /// <inheritdoc/>
    public override bool CanRenameInPlace(DmSchemaElementType elementType) =>
        elementType is DmSchemaElementType.Index or DmSchemaElementType.UniqueConstraint;
}
