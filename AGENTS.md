# Repository guidance

This repository's assistant and contributor guidance lives in this `AGENTS.md`. Do not create or use a `copilot-instructions.md` file.

## Build, test, and lint

The solution targets .NET 10 and pins the SDK in `global.json`. NuGet dependency versions are centrally managed in `Directory.Packages.props`; common project properties are in `Directory.Build.props`.

```sh
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet pack -c Release
```

Test a single method with the .NET 10 Microsoft.Testing.Platform runner and xUnit v3:

```sh
dotnet test --project tests/flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests/flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests.csproj --filter-method flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests.SqlConnectCommandTests.Link_EncodesOptionsAndOmitsPasswordByDefault
```

Packages are written to `artifacts/packages`. Local builds default to `0.0.0-local`; set `-p:Version=<version>` to build or pack with an explicit version. GitHub Actions workflow files can be checked with `actionlint` when it is installed; there is no repository-defined lint script.

## Architecture

- `src/flcdrg.Aspire.Hosting.Sql.Commands.VsCode` is the package. `WithSqlConnectCommand()` overloads register Aspire resource commands on SQL Server, SQL databases, Azure SQL servers, and Azure SQL databases.
- The connect command resolves the resource's connection string when invoked. `SqlConnectLinks` translates supported SQL connection settings to an encoded `vscode://ms-mssql.mssql/connect` URI; the desktop launcher opens that URI on the AppHost machine. Successful launch means only that opening was requested, not that SQL connected.
- Connection translation uses `SqlConnectionStringBuilder` and an explicit allowlist. Reject unsupported authentication modes and connection-string options rather than silently dropping them. Passwords are excluded from links unless the caller explicitly opts in.
- The separate `copy-sql-password` command returns only SQL-login passwords in a text response. Its enabled state is restricted to running SQL resources that can provide such a password. Treat response data as sensitive; never put password values in messages or logs.
- `tests/flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests` tests command registration, URI construction, resource connection-string resolution, launch behavior, and password response/state. It uses Aspire test resources and a fake desktop launcher.
- `samples/SqlConnectSample.AppHost` demonstrates local SQL Server and Azure SQL AppHost wiring. `UseAzureSql=true` selects Azure SQL; the default uses a local SQL Server container.

## Versioning and release behavior

- Agent-generated commit messages and PR titles must follow the Conventional Commits format (for example, `feat: ...`, `fix: ...`, or `feat(scope)!: ...`).
- Release Drafter in `.github/release-drafter.yml` derives the release and package version from merged PR titles: a breaking `!` increments major, `feat` increments minor, and all other or unrecognized titles increment patch. The highest increment among PRs since the latest published release wins; with no PRs, the fallback is patch. Labels, PR bodies, and direct commit messages do not drive version selection.
- On `main`, `.github/workflows/build.yml` resolves the version without updating the draft, then builds, tests, and packs that commit. After success it checks the draft and replaces its package and symbol assets. Wait for this workflow to finish before publishing the GitHub release manually.
- `.github/workflows/publish.yml` publishes the attached assets to NuGet.org after checking package ID, version, and source commit against the release tag. Do not rebuild during publication.
