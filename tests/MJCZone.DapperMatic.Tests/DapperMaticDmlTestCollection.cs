namespace MJCZone.DapperMatic.Tests;

/// <summary>
/// Collection definition for DapperMatic DML type mapping tests.
/// Disables parallelization due to global Dapper type mapping state (SqlMapper.TypeMapProvider).
/// </summary>
[CollectionDefinition("DapperMaticDmlTests", DisableParallelization = true)]
public class DapperMaticDmlTestCollection { }
