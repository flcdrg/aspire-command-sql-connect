using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using flcdrg.Aspire.Hosting.Sql.Commands.VsCode;

namespace Aspire.Hosting;

/// <summary>Registers commands for opening SQL resources in VS Code.</summary>
public static class SqlConnectCommandExtensions
{
    /// <summary>Adds the VS Code SQL connection command to a SQL Server.</summary>
    public static IResourceBuilder<SqlServerServerResource> WithSqlConnectCommand(
        this IResourceBuilder<SqlServerServerResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds the VS Code SQL connection command to a SQL Server database.</summary>
    public static IResourceBuilder<SqlServerDatabaseResource> WithSqlConnectCommand(
        this IResourceBuilder<SqlServerDatabaseResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds the VS Code SQL connection command to an Azure SQL server.</summary>
    public static IResourceBuilder<AzureSqlServerResource> WithSqlConnectCommand(
        this IResourceBuilder<AzureSqlServerResource> builder, bool includePassword = false) => Register(builder, includePassword);

    /// <summary>Adds the VS Code SQL connection command to an Azure SQL database.</summary>
    public static IResourceBuilder<AzureSqlDatabaseResource> WithSqlConnectCommand(
        this IResourceBuilder<AzureSqlDatabaseResource> builder, bool includePassword = false) => Register(builder, includePassword);

    private static IResourceBuilder<T> Register<T>(IResourceBuilder<T> builder, bool includePassword)
        where T : IResourceWithConnectionString
    {
        ArgumentNullException.ThrowIfNull(builder);
        var handler = new SqlConnectCommand(builder.Resource, includePassword, new DesktopLauncher());
        return builder.WithCommand("connect-vscode-mssql", "Connect with VS Code", handler.ExecuteAsync,
            new CommandOptions
            {
                Description = "Open this SQL resource using the VS Code mssql extension on the AppHost machine.",
                IconName = "Open"
            });
    }
}
