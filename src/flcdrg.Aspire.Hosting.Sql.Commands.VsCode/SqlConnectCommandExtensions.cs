using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using flcdrg.Aspire.Hosting.Sql.Commands.VsCode;

namespace Aspire.Hosting;

/// <summary>Registers commands for opening SQL resources in VS Code and displaying SQL passwords for copying.</summary>
public static class SqlConnectCommandExtensions
{
    /// <summary>Adds VS Code connection and SQL password copy commands to a SQL Server.</summary>
    public static IResourceBuilder<SqlServerServerResource> WithSqlConnectCommand(
        this IResourceBuilder<SqlServerServerResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds VS Code connection and SQL password copy commands to a SQL Server database.</summary>
    public static IResourceBuilder<SqlServerDatabaseResource> WithSqlConnectCommand(
        this IResourceBuilder<SqlServerDatabaseResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds VS Code connection and SQL password copy commands to an Azure SQL server.</summary>
    public static IResourceBuilder<AzureSqlServerResource> WithSqlConnectCommand(
        this IResourceBuilder<AzureSqlServerResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds VS Code connection and SQL password copy commands to an Azure SQL database.</summary>
    public static IResourceBuilder<AzureSqlDatabaseResource> WithSqlConnectCommand(
        this IResourceBuilder<AzureSqlDatabaseResource> builder, bool includePassword = false) => Register(builder, includePassword);

    private static IResourceBuilder<T> Register<T>(IResourceBuilder<T> builder, bool includePassword)
        where T : IResourceWithConnectionString
    {
        ArgumentNullException.ThrowIfNull(builder);
        var handler = new SqlConnectCommand(builder.Resource, includePassword, new DesktopLauncher());
        var passwordHandler = new SqlPasswordCommand(builder.Resource);
        builder.WithCommand("copy-sql-password", "Copy SQL password", passwordHandler.ExecuteAsync,
            new CommandOptions
            {
                Description = "Show the SQL-login password in a response dialog, then use Copy. The password is also returned to CLI/API callers.",
                IconName = "Copy",
                UpdateState = passwordHandler.UpdateState
            });
        return builder.WithCommand("connect-vscode-mssql", "Connect with VS Code", handler.ExecuteAsync,
            new CommandOptions
            {
                Description = "Open this SQL resource using the VS Code mssql extension on the AppHost machine.",
                IconName = "Open"
            });
    }
}
