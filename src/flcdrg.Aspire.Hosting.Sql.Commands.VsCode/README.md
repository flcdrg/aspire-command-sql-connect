# Aspire SQL Connect for VS Code

Add a **Connect with VS Code** command to SQL Server and Azure SQL servers and databases:

```csharp
var sql = builder.AddSqlServer("sql").WithSqlConnectCommand();
sql.AddDatabase("db").WithSqlConnectCommand();
```

Requires VS Code with the mssql extension and the registered `vscode://` handler on the AppHost machine. Passwords are omitted unless explicitly enabled using `includePassword: true`. Password-bearing URIs can be logged by the extension and exposed to the OS or other applications. See the [repository documentation](https://github.com/flcdrg/aspire-command-sql-connect) for supported authentication, security considerations and samples.

Registration also adds **Copy SQL password**, which opens a text response dialog so you can click Copy. It is disabled for resources that are not running and Entra-only Azure SQL resources; SQL Server and Azure SQL `RunAsContainer()` are supported. Execution requires a non-empty SQL-login password and never returns Entra service-principal secrets.

The password is returned as command data, including to CLI/API callers. Protect command responses and clipboard history. No clipboard is changed automatically and no clipboard history is cleared.
