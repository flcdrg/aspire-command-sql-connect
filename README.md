# Aspire SQL Connect for VS Code

Adds a **Connect with VS Code** resource command for SQL Server and Azure SQL servers and databases. It asks the AppHost machine to open the [VS Code mssql extension](https://marketplace.visualstudio.com/items?itemName=ms-mssql.mssql); a successful command only confirms the launch request, not the connection.

## Install

```shell
dotnet add package flcdrg.Aspire.Hosting.Sql.Commands.VsCode
```

Requires .NET 10, Aspire 17.0.1 or later in the same Aspire release family, VS Code with the mssql extension installed, and a registered `vscode://` protocol handler on the AppHost machine. The SQL resource must be ready and reachable from that machine. Remote dashboard users do not launch VS Code on their own computer.

## Usage

```csharp
var sql = builder.AddSqlServer("sql");
sql.WithSqlConnectCommand();
sql.AddDatabase("appdb").WithSqlConnectCommand();

var azure = builder.AddAzureSqlServer("azure");
azure.WithSqlConnectCommand();
azure.AddDatabase("cloud-db").WithSqlConnectCommand();
```

Select **Connect with VS Code** on the server or database resource in the Aspire dashboard, or invoke `connect-vscode-mssql` with the Aspire CLI. The extension's `/connect` action may connect using an existing matching profile or open a prefilled connection dialog; a saved profile can take precedence over supplied options. Sign in or enter a password if needed.

The same registration also adds **Copy SQL password** (`copy-sql-password`). Select it to open a text response dialog, then click **Copy** to copy the password on your dashboard computer. It does not automatically write to the clipboard or launch VS Code. Only SQL-login passwords are returned, never Entra service-principal secrets.

The password command is disabled for resources that are not running and for Azure SQL resources using Entra authentication. Azure SQL configured with `RunAsContainer()` is supported. Availability is based on resource type and running state; unusual passwordless SQL configurations may show an enabled command, but execution checks again and returns a no-password message.

The command resolves the resource's connection string when invoked and translates the server (including an assigned port), database, user, authentication, `Encrypt` and `TrustServerCertificate` into individual URI options. SQL login, integrated authentication, Active Directory Default and Active Directory Service Principal are supported. Other authentication modes or additional connection-string options are rejected instead of silently changing their meaning. Actual availability depends on the mssql extension and SQL Tools Service version.

### Passwords

Passwords are omitted by default. To include a password, explicitly opt in:

```csharp
sql.WithSqlConnectCommand(includePassword: true);
```

**Warning:** password-bearing URIs can be exposed through the OS, process arguments and protocol handlers. The current mssql extension logs the full incoming URI, including the password. The command does not override the extension's password-saving default, which may save a supplied password. Use this option only in a trusted environment.

**Copy SQL password** avoids placing the password in the URI, but deliberately exposes it in the command response: CLI/API callers can retrieve it too, and CLI output can be captured or redirected. Treat dashboard access, command responses and clipboard history as sensitive; do not share or log password responses. The command does not clear your clipboard.

## Sample

With a local container runtime running:

```shell
aspire run --apphost samples/SqlConnectSample.AppHost/SqlConnectSample.AppHost.csproj
```

The sample defaults to a local SQL Server container. To use Azure SQL instead, configure Aspire Azure provisioning and set `UseAzureSql=true` before starting. This can create billable Azure resources. Azure access, networking and database permissions must already be configured appropriately.

## Build and release

Run `dotnet test -c Release` and `dotnet pack -c Release`. Packages are written to `artifacts/packages`. The build workflow prepares release-draft assets on `main`; the publish workflow pushes release assets to NuGet.org after a release is published. Configure a NuGet.org trusted publisher for this repository and `.github/workflows/publish.yml`, the GitHub `production` environment, and its `NUGET_USER` secret before releasing. Building does not publish a package.
