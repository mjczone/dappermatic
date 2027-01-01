using System.Data;
using Dapper;
using MJCZone.DapperMatic.DataAnnotations;
using MJCZone.DapperMatic.Models;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("my_app")]
    protected virtual async Task Can_perform_simple_crud_on_primary_key_constraints_Async(string? schemaName)
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, schemaName);

        const string tableName = "testWithPk";
        const string columnName = "testColumn";
        const string primaryKeyName = "testPk";

        await db.CreateTableIfNotExistsAsync(
            schemaName,
            tableName,
            [new DmColumn(schemaName, tableName, columnName, typeof(int), defaultExpression: "1", isNullable: false)]
        );
        Output.WriteLine("Primary Key Exists: {0}.{1}", tableName, primaryKeyName);
        var exists = await db.DoesPrimaryKeyConstraintExistAsync(schemaName, tableName);
        Assert.False(exists);
        Output.WriteLine("Creating primary key: {0}.{1}", tableName, primaryKeyName);
        await db.CreatePrimaryKeyConstraintIfNotExistsAsync(
            schemaName,
            tableName,
            primaryKeyName,
            [new DmOrderedColumn(columnName)]
        );
        Output.WriteLine("Primary Key Exists: {0}.{1}", tableName, primaryKeyName);
        exists = await db.DoesPrimaryKeyConstraintExistAsync(schemaName, tableName);
        Assert.True(exists);
        Output.WriteLine("Dropping primary key: {0}.{1}", tableName, primaryKeyName);
        await db.DropPrimaryKeyConstraintIfExistsAsync(schemaName, tableName);
        Output.WriteLine("Primary Key Exists: {0}.{1}", tableName, primaryKeyName);
        exists = await db.DoesPrimaryKeyConstraintExistAsync(schemaName, tableName);
        Assert.False(exists);
        await db.DropTableIfExistsAsync(schemaName, tableName);
    }

    /// <summary>
    /// A key can have a name that DapperMatic would not give it, such as one with capitals that another tool created.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("my_app")]
    protected virtual async Task Primary_key_with_a_name_from_another_tool_is_dropped_Async(string? schemaName)
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, schemaName);
        await CreateTableWithStoredKeyNameAsync(db, schemaName, "pk_drop");

        Assert.True(await db.DropPrimaryKeyConstraintIfExistsAsync(schemaName, "pk_drop"));
        Assert.False(await db.DoesPrimaryKeyConstraintExistAsync(schemaName, "pk_drop"));

        await db.DropTableIfExistsAsync(schemaName, "pk_drop");
    }

    /// <summary>
    /// Renaming a key changes nothing else: it is enforced, and a foreign key uses it. MySQL calls every key PRIMARY.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("my_app")]
    protected virtual async Task Primary_key_is_renamed_Async(string? schemaName)
    {
        using var db = await OpenConnectionAsync();
        await InitFreshSchemaAsync(db, schemaName);
        await db.DropTableIfExistsAsync(schemaName, "pk_rename_child");
        await CreateTableWithStoredKeyNameAsync(db, schemaName, "pk_rename");
        var table = db.GetSchemaQualifiedTableName(schemaName, "pk_rename");
        var child = db.GetSchemaQualifiedTableName(schemaName, "pk_rename_child");
        await db.ExecuteAsync(
            $"CREATE TABLE {child} (id int NOT NULL, CONSTRAINT fk_pk_rename FOREIGN KEY (id) REFERENCES {table} (id))"
        );
        await db.ExecuteAsync($"INSERT INTO {child} (id) VALUES (1)");

        var renames = db.SupportsPrimaryKeyNames();
        Assert.Equal(renames, await db.RenamePrimaryKeyConstraintIfExistsAsync(schemaName, "pk_rename", "pk_renamed"));
        var key = await db.GetPrimaryKeyConstraintAsync(schemaName, "pk_rename");
        Assert.Equal("id", key!.Columns.Single().ColumnName, ignoreCase: true);
        Assert.Equal(db.GetDbProviderType() != DbProviderType.MySql, renames);
        if (renames)
        {
            Assert.Equal("pk_renamed", key.ConstraintName);
        }

        // It has this name already, and a table can have no key
        Assert.False(await db.RenamePrimaryKeyConstraintIfExistsAsync(schemaName, "pk_rename", "pk_renamed"));
        Assert.False(await db.RenamePrimaryKeyConstraintIfExistsAsync(schemaName, "pk_rename_child", "pk_renamed2"));
        Assert.False(await db.RenamePrimaryKeyConstraintIfExistsAsync(schemaName, "pk_rename_missing", "pk_renamed2"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            db.RenamePrimaryKeyConstraintIfExistsAsync(schemaName, "pk_rename", "pk renamed")
        );

        await Assert.ThrowsAnyAsync<Exception>(() => db.ExecuteAsync($"INSERT INTO {table} (id) VALUES (1)"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {table}"));
        Assert.Equal(1, await db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {child}"));
        Assert.NotNull(await db.GetForeignKeyConstraintAsync(schemaName, "pk_rename_child", "fk_pk_rename"));

        await db.DropTableIfExistsAsync(schemaName, "pk_rename_child");
        await db.DropTableIfExistsAsync(schemaName, "pk_rename");
    }

    /// <summary>
    /// The key of an auto-incremented column is renamed too, by the model class, and in a transaction that is rolled back.
    /// </summary>
    [Fact]
    protected virtual async Task Primary_key_of_an_auto_incremented_column_is_renamed_Async()
    {
        using var db = await OpenConnectionAsync();
        await db.DropTableIfExistsAsync<PrimaryKeyRenameTarget>();
        await db.CreateTableIfNotExistsAsync<PrimaryKeyRenameTarget>();
        await db.ExecuteAsync("INSERT INTO pk_rename_auto (name) VALUES ('a')");
        var renames = db.SupportsPrimaryKeyNames();

        using (var tx = db.BeginTransaction())
        {
            Assert.Equal(
                renames,
                await db.RenamePrimaryKeyConstraintIfExistsAsync<PrimaryKeyRenameTarget>("pk_rolled_back", tx)
            );
            tx.Rollback();
        }

        if (renames)
        {
            var before = await db.GetPrimaryKeyConstraintAsync<PrimaryKeyRenameTarget>();
            Assert.Equal("pk_rename_auto_first", before!.ConstraintName, ignoreCase: true);
        }

        Assert.Equal(renames, await db.RenamePrimaryKeyConstraintIfExistsAsync<PrimaryKeyRenameTarget>("pk_second"));
        await db.ExecuteAsync("INSERT INTO pk_rename_auto (name) VALUES ('b')");
        Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT MAX(id) FROM pk_rename_auto"));

        var table = await db.GetTableAsync<PrimaryKeyRenameTarget>();
        Assert.True(table!.Columns.Single(c => c.IsPrimaryKey).IsAutoIncrement);
        if (renames)
        {
            Assert.Equal("pk_second", table.PrimaryKeyConstraint!.ConstraintName);
        }

        await db.DropTableIfExistsAsync<PrimaryKeyRenameTarget>();
    }

    [DmTable(tableName: "pk_rename_auto")]
    [DmPrimaryKeyConstraint(constraintName: "pk_rename_auto_first")]
    private sealed class PrimaryKeyRenameTarget
    {
        [DmColumn("id", isPrimaryKey: true, isAutoIncrement: true)]
        public int Id { get; set; }

        [DmColumn("name", length: 50)]
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// Creates a table with one row, and a primary key called <c>PK Users</c>.
    /// </summary>
    private static async Task CreateTableWithStoredKeyNameAsync(IDbConnection db, string? schemaName, string tableName)
    {
        await db.DropTableIfExistsAsync(schemaName, tableName);
        var table = db.GetSchemaQualifiedTableName(schemaName, tableName);
        var key = db.GetQuotedIdentifier("PK_Users").Replace('_', ' ');
        await db.ExecuteAsync($"CREATE TABLE {table} (id int NOT NULL, CONSTRAINT {key} PRIMARY KEY (id))");
        await db.ExecuteAsync($"INSERT INTO {table} (id) VALUES (1)");
    }
}
