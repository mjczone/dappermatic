# Standards

These are the rules for the code, the tests and the documentation in this repository. Look at the files next to yours first: when this page does not answer a question, do what they do.

The `ConventionTests` check the rules marked with ✔. They need no database and take a few seconds:

```bash
dotnet test tests/MJCZone.DapperMatic.Tests --filter FullyQualifiedName~Conventions
```

Each rule has a list of exceptions in the test, with a reason for each. Add an exception only when the rule is wrong for your code. An exception marked `older` is code from before the rule was checked, and it should be fixed some day. Do not add new ones of that kind.

## Files and names

- A file has one type, and the name of that type. ✔
- A part of a partial class is in `{Class}.{Category}.cs`, such as `MySqlMethods.Indexes.cs`. ✔
- A category names the subject (`Indexes`, `Triggers`), not the work that led to it.
- Extension methods on a connection are in `DbConnectionExtensions_{Category}Methods.cs`.
- Models start with `Dm`. A model for one database also has its name: `DmPostgreSqlPolicy`.
- Name things by what they are in the database: `MigrateSchemasAsync`, not `MigrateTenantsAsync`.
- Lists over several lines end with a comma. Lines do not end with spaces.
- Keep the line endings that a file has, and do not reformat a whole file to change a few lines.

## Where code goes

- Code for one database is in `Providers/{Database}`, behind `IDatabaseMethods`, with a default in `DatabaseMethodsBase`. Shared code does not ask which database it has. ✔
- What only one database has is on its own interface, such as `IPostgreSqlMethods`. `db.PostgreSql()` has the same methods with the same parameters. ✔
- Type handlers are in `TypeMapping/Handlers`. ✔
- There is one package. It needs Dapper and nothing else. ✔
- The library has no typed queries and no web features.

## SQL

- SQL that changes something comes from a `Sql...` method in `{Provider}Methods.Strings.cs`. ✔
- SQL that reads the catalog goes there too when more than one method needs it. Savepoints, pragmas, locks and session settings may stay where they are used.
- Values are parameters. Names go through `NormalizeName` and the quoting methods. A name can have any character, so it is never in SQL without quotes. In a text such as the argument of `sp_rename`, it goes through `ToTextLiteral`.
- SQL that an application gives, such as the condition of a check, goes through `SqlExpressionValidator`.
- A comparison with a pattern of `ToLikeString` ends with `ESCAPE '!'`. ✔
- A savepoint has a new name each time, as in `NewSavepoint()`, because another one can be inside it. ✔

## Methods and models

- Every kind of database object has the standard methods: `Does...ExistAsync`, `Get...Async` for one, for all and for the names, `Create...IfNotExistsAsync`, `Rename...IfExistsAsync` and `Drop...IfExistsAsync`. ✔
- Add `Alter...IfExistsAsync` when the object can be changed.
- `Create...` takes a model, and has an overload with parameters. Methods for tables and their parts also have an overload for a .NET type.
- A method that creates or renames something calls `RequireSupportedName` before it changes anything. ✔
- A method that renames something refuses an empty new name first, with `ArgumentException.ThrowIfNullOrWhiteSpace`.
- A method returns `false` when there is nothing to do, or the database ignores that detail. It throws `NotSupportedException` when the database cannot do what was asked, and `ArgumentException` for a bad name, on every database.
- What a model can create, `GetTableAsync` reads back, so that the model it returns creates the same thing again.
- Never change a model that was passed in. `DmTableFactory` shares its models with the whole process. Use `Copy()`.
- Nothing is dropped unless the model says so. What differs and is not changed is reported.
- What is dropped to be created again comes back with everything it had: permissions, comments, owner.
- A new property of a model is in its fingerprint, or the migrator does not see when it changes.

## Tests

- Tests run on real databases, in every version that DapperMatic supports.
- Tests for every database are in `DatabaseMethodsTests.{Category}.cs`.
- Tests for one database are in `ProviderDDLTests/{Provider}DatabaseMethodsTests.{Category}.cs`, as a part of the class of that provider. ✔
- Tests of values that Dapper reads and writes are in `ProviderDMLTests/{Provider}DapperMaticDmlTests.cs`. ✔
- Run a new test for a bug on the old code too. It must fail there.
- A new feature that a model can describe has a test that reads it back and creates it again (`AssertCreatesTheSameAgainAsync`).

## Documentation

- Write short, active sentences. Start with what the reader wants to do.
- Do not explain why the code is built the way it is.
- Examples compile.
- A new page is in the sidebar and on the overview page of its section.

## Before each commit

Run the `ConventionTests`, then read the list of changed files and check what a program cannot:

1. Does each new file look like the files next to it, in name, folder and contents?
2. Is there anything for one database in a shared file, also without `DbProviderType` in it?
3. Does a new method exist for every provider, or throw a clear error where the database has no such thing?
4. Is a model that was passed in left alone?
5. Does everything that can be created also come back from `GetTableAsync`?
6. Do the tests cover every database that the change touches, and did the new ones fail before the change?
7. Do the guide and the XML comments say what the code does now?
8. Does the build have no warnings?
