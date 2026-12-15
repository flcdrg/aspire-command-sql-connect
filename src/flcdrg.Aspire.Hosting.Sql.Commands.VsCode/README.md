# Aspire SQL Connect for VS Code

Add a **Connect with VS Code** command to SQL Server and Azure SQL servers and databases:

```csharp
var sql = builder.AddSqlServer("sql").WithSqlConnectCommand();
sql.AddDatabase("db").WithSqlConnectCommand();
```

Requires VS Code with the mssql extension and the registered `vscode://` handler on the AppHost machine. Passwords are omitted unless explicitly enabled using `includePassword: true`. Password-bearing URIs can be logged by the extension and exposed to the OS or other applications. See the [repository documentation](https://github.com/flcdrg/aspire-command-sql-connect) for supported authentication, security considerations and samples.
