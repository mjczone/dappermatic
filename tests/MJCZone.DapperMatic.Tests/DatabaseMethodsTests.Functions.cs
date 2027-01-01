using System.Data;
using System.Data.Common;
using MJCZone.DapperMatic.Models;
using MJCZone.DapperMatic.Providers.Base;

namespace MJCZone.DapperMatic.Tests;

public abstract partial class DatabaseMethodsTests
{
    /// <summary>
    /// Checks that functions come back from the database as they were declared, and that those read from it can be created again.
    /// </summary>
    internal static async Task AssertFunctionsRoundTripAsync<TTrigger, TFunction>(
        IDbConnection db,
        DatabaseConnectionMethodsWithFunctions<TTrigger, TFunction> methods,
        params TFunction[] functions
    )
        where TTrigger : DmProviderTrigger
        where TFunction : DmProviderFunction
    {
        foreach (var function in functions)
        {
            await methods.DropFunctionIfExistsAsync(function.SchemaName, function.FunctionName);
            Assert.True(await methods.CreateFunctionIfNotExistsAsync(function));
            Assert.False(await methods.CreateFunctionIfNotExistsAsync(function));
        }

        var stored = new List<TFunction>();
        foreach (var function in functions)
        {
            var read = await methods.GetFunctionAsync(function.SchemaName, function.FunctionName);
            Assert.NotNull(read);
            Assert.Null(read.OtherFeatures);
            foreach (var (declared, actual) in function.GetFacets().Zip(read.GetFacets()))
            {
                Assert.Equal(declared.Key, actual.Key);
                if (declared.Key is "parameters" or "returns" or "body")
                {
                    // The server writes the types in its own way
                    Assert.Equal(declared.Value is null, actual.Value is null);
                }
                else
                {
                    Assert.Equal((function.FunctionName, declared.Key, declared.Value), (function.FunctionName, actual.Key, actual.Value));
                }
            }

            stored.Add(read);
            Assert.True(await methods.DropFunctionIfExistsAsync(function.SchemaName, function.FunctionName));
            Assert.False(await methods.DoesFunctionExistAsync(function.SchemaName, function.FunctionName));
        }

        foreach (var function in stored)
        {
            Assert.True(await methods.CreateFunctionIfNotExistsAsync(function));
            var again = await methods.GetFunctionAsync(function.SchemaName, function.FunctionName);
            Assert.Equal(function.GetFacets(), again!.GetFacets());
        }
    }

    /// <summary>
    /// Changes and renames a function with the attribute of a class, and checks that a refused change keeps the old one.
    /// </summary>
    internal static async Task AssertFunctionCrudAsync<TTrigger, TFunction, TModel>(
        DatabaseConnectionMethodsWithFunctions<TTrigger, TFunction> methods,
        TFunction changed,
        TFunction refused,
        Func<string, Task<int>> callAsync
    )
        where TTrigger : DmProviderTrigger
        where TFunction : DmProviderFunction
    {
        await methods.DropFunctionIfExistsAsync<TModel>();
        await methods.DropFunctionIfExistsAsync(null, "fn_renamed");
        Assert.False(await methods.AlterFunctionIfExistsAsync<TModel>());
        Assert.True(await methods.CreateFunctionIfNotExistsAsync<TModel>());
        Assert.True(await methods.DoesFunctionExistAsync<TModel>());
        Assert.Contains("fn_twice", await methods.GetFunctionNamesAsync(null, "fn_*"));
        Assert.Equal(10, await callAsync("fn_twice"));

        Assert.True(await methods.AlterFunctionIfExistsAsync(changed));
        Assert.Equal(15, await callAsync("fn_twice"));

        await Assert.ThrowsAnyAsync<DbException>(() => methods.AlterFunctionIfExistsAsync(refused));
        Assert.Equal(15, await callAsync("fn_twice"));

        Assert.True(await methods.RenameFunctionIfExistsAsync<TModel>("fn_renamed"));
        Assert.False(await methods.RenameFunctionIfExistsAsync<TModel>("fn_renamed"));
        Assert.Equal(15, await callAsync("fn_renamed"));
        Assert.True(await methods.AlterFunctionIfExistsAsync((TFunction)changed.WithName(null, "fn_renamed")));
        Assert.True(await methods.DropFunctionIfExistsAsync(null, "fn_renamed"));
        Assert.False(await methods.DoesFunctionExistAsync(null, "fn_renamed"));
    }
}
