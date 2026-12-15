using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using flcdrg.Aspire.Hosting.Sql.Commands.VsCode;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests;

public class SqlConnectCommandTests
{
    [Fact]
    public void Registration_AddsCommandsToAllFourResourceTypes()
    {
        var app = DistributedApplication.CreateBuilder();
        var server = app.AddSqlServer("server");
        var database = server.AddDatabase("database");
        var azure = app.AddAzureSqlServer("azure");
        var azureDatabase = azure.AddDatabase("azure-database");

        Assert.Same(server, server.WithSqlConnectCommand());
        Assert.Same(database, database.WithSqlConnectCommand());
        Assert.Same(azure, azure.WithSqlConnectCommand());
        Assert.Same(azureDatabase, azureDatabase.WithSqlConnectCommand());
        Assert.All(new IResource[] { server.Resource, database.Resource, azure.Resource, azureDatabase.Resource },
            resource => Assert.Single(resource.Annotations.OfType<ResourceCommandAnnotation>(), c => c.Name == "connect-vscode-mssql"));
    }

    [Fact]
    public void Link_EncodesOptionsAndOmitsPasswordByDefault()
    {
        var link = SqlConnectLinks.Create(
            "Server=tcp:localhost,31433;Database=\"db; +?\";User ID=\"user +\";Password=\"p; +&=?\";TrustServerCertificate=true;Encrypt=true", false);

        Assert.Equal("vscode://ms-mssql.mssql/connect?server=tcp%3Alocalhost%2C31433&authenticationType=SqlLogin&database=db%3B%20%2B%3F&user=user%20%2B&encrypt=Mandatory&trustServerCertificate=true", link);
        Assert.DoesNotContain("password=", link);
        Assert.DoesNotContain("connectionString=", link);
        Assert.DoesNotContain("savePassword=", link);
    }

    [Fact]
    public void Link_IncludesEncodedPasswordOnlyWhenRequested()
    {
        var link = SqlConnectLinks.Create("Server=localhost;User ID=sa;Password=\"p; +&=?\"", true);
        Assert.Contains("&password=p%3B%20%2B%26%3D%3F", link);
    }

    [Theory]
    [InlineData("Authentication=Active Directory Default", "ActiveDirectoryDefault")]
    [InlineData("Authentication=Active Directory Service Principal", "ActiveDirectoryServicePrincipal")]
    [InlineData("Authentication=Sql Password", "SqlLogin")]
    [InlineData("Integrated Security=true", "Integrated")]
    public void Link_MapsSupportedAuthentication(string options, string expected) =>
        Assert.Contains("&authenticationType=" + expected, SqlConnectLinks.Create("Server=sql.example;" + options, false));

    [Theory]
    [InlineData("false", "Optional")]
    [InlineData("true", "Mandatory")]
    [InlineData("Strict", "Strict")]
    public void Link_MapsEncryptionModes(string encrypt, string expected) =>
        Assert.Contains("&encrypt=" + expected, SqlConnectLinks.Create("Server=sql.example;Encrypt=" + encrypt, false));

    [Theory]
    [InlineData("Authentication=Active Directory Managed Identity")]
    [InlineData("Authentication=Active Directory Interactive")]
    [InlineData("Host Name In Certificate=example.com")]
    public void Link_RejectsUnsupportedOptions(string options) =>
        Assert.Throws<UnsupportedSqlConnectionException>(() => SqlConnectLinks.Create("Server=sql.example;" + options, false));

    [Fact]
    public void Link_RejectsMissingServer() =>
        Assert.Throws<ArgumentException>(() => SqlConnectLinks.Create("Database=test", false));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Command_ResolvesAtInvocationAndHonorsPasswordOptIn(bool includePassword)
    {
        var resource = new TestResource { ConnectionString = "Server=localhost,32100;Database=real-db;User ID=sa;Password=secret" };
        var launcher = new FakeLauncher();
        var command = new SqlConnectCommand(resource, includePassword, launcher);
        resource.ConnectionString = "Server=localhost,32101;Database=real-db;User ID=sa;Password=secret";

        var result = await command.ExecuteAsync(Context(TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Contains("localhost%2C32101", launcher.Link);
        Assert.Contains("database=real-db", launcher.Link);
        Assert.Equal(includePassword, launcher.Link!.Contains("password=secret"));
        Assert.DoesNotContain("secret", result.Message);
    }

    [Fact]
    public async Task Command_ResolvesSqlServerDatabaseAndAllocatedPort()
    {
        var app = DistributedApplication.CreateBuilder();
        var password = app.AddParameter("sql-password", "TestPassword123!", secret: true);
        var server = app.AddSqlServer("server", password);
        var database = server.AddDatabase("logical", "actual-db");
        var endpoint = Assert.Single(server.Resource.Annotations.OfType<EndpointAnnotation>(), e => e.Name == "tcp");
#pragma warning disable CS0618
        endpoint.AllocatedEndpoint = new AllocatedEndpoint(endpoint, "localhost", 32100);
#pragma warning restore CS0618
        var launcher = new FakeLauncher();

        var result = await new SqlConnectCommand(database.Resource, false, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Contains("%2C32100", launcher.Link);
        Assert.Contains("database=actual-db", launcher.Link);
        Assert.Contains("trustServerCertificate=true", launcher.Link);
        Assert.DoesNotContain("TestPassword", launcher.Link);
    }

    [Fact]
    public async Task Command_ResolvesAzureDatabaseAndDefaultEntraAuthentication()
    {
        var app = DistributedApplication.CreateBuilder();
        var server = app.AddAzureSqlServer("azure").Resource;
        var database = app.CreateResourceBuilder(server).AddDatabase("logical", "actual-db").Resource;
        server.Outputs[server.FullyQualifiedDomainName.Name] = "example.database.windows.net";
        server.ProvisioningTaskCompletionSource = new();
        server.ProvisioningTaskCompletionSource.SetResult();
        var launcher = new FakeLauncher();

        var result = await new SqlConnectCommand(database, false, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Contains("example.database.windows.net%2C1433", launcher.Link);
        Assert.Contains("database=actual-db", launcher.Link);
        Assert.Contains("authenticationType=ActiveDirectoryDefault", launcher.Link);
        Assert.Contains("encrypt=Mandatory", launcher.Link);
    }

    [Fact]
    public async Task Command_ResolvesAzureSqlRunAsContainer()
    {
        var app = DistributedApplication.CreateBuilder();
        app.Configuration["Parameters:azure-password"] = "TestPassword123!";
        var server = app.AddAzureSqlServer("azure").RunAsContainer();
        var database = server.AddDatabase("logical", "actual-db");
        var endpoint = Assert.Single(server.Resource.Annotations.OfType<EndpointAnnotation>(), e => e.Name == "tcp");
#pragma warning disable CS0618
        endpoint.AllocatedEndpoint = new AllocatedEndpoint(endpoint, "localhost", 32110);
#pragma warning restore CS0618
        var launcher = new FakeLauncher();

        var result = await new SqlConnectCommand(database.Resource, false, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));

        Assert.True(result.Success);
        Assert.Contains("%2C32110", launcher.Link);
        Assert.Contains("database=actual-db", launcher.Link);
        Assert.Contains("authenticationType=SqlLogin", launcher.Link);
    }

    [Fact]
    public async Task Command_MissingConnectionFailsWithoutLaunching()
    {
        var launcher = new FakeLauncher();
        var result = await new SqlConnectCommand(new TestResource(), false, launcher).ExecuteAsync(Context(TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.Contains("unavailable", result.Message);
        Assert.Null(launcher.Link);
    }

    [Fact]
    public async Task Command_LaunchFailureDoesNotLeakSecrets()
    {
        var launcher = new FakeLauncher { Error = new InvalidOperationException("password=secret") };
        var result = await new SqlConnectCommand(new TestResource { ConnectionString = "Server=local;Password=secret" }, true, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.DoesNotContain("secret", result.Message);
    }

    [Fact]
    public async Task Command_ResolutionFailureDoesNotLeakSecrets()
    {
        var launcher = new FakeLauncher();
        var resource = new TestResource { Error = new Exception("password=secret") };
        var result = await new SqlConnectCommand(resource, true, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.DoesNotContain("secret", result.Message);
        Assert.Null(launcher.Link);
    }

    [Fact]
    public async Task Command_UnsupportedAuthenticationDoesNotLaunch()
    {
        var launcher = new FakeLauncher();
        var result = await new SqlConnectCommand(new TestResource { ConnectionString = "Server=local;Authentication=Active Directory Managed Identity" }, false, launcher)
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.Contains("unsupported", result.Message);
        Assert.Null(launcher.Link);
    }

    [Fact]
    public async Task Command_CancellationDoesNotLaunch()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var launcher = new FakeLauncher();
        var result = await new SqlConnectCommand(new TestResource { ConnectionString = "Server=local" }, false, launcher)
            .ExecuteAsync(Context(cancellation.Token));
        Assert.False(result.Success);
        Assert.Null(launcher.Link);
    }

    private static ExecuteCommandContext Context(CancellationToken cancellationToken) => new()
    {
        Services = new ServiceCollection().BuildServiceProvider(),
        ResourceName = "sql",
        CancellationToken = cancellationToken,
        Logger = NullLogger.Instance,
        Arguments = new InteractionInputCollection([])
    };

    private sealed class TestResource() : Resource("test"), IResourceWithConnectionString
    {
        public string? ConnectionString { get; set; }
        public Exception? Error { get; init; }
        public ReferenceExpression ConnectionStringExpression => ReferenceExpression.Create($"{ConnectionString}");
        public ValueTask<string?> GetConnectionStringAsync(CancellationToken cancellationToken = default) => Error is null
            ? ValueTask.FromResult(ConnectionString)
            : ValueTask.FromException<string?>(Error);
    }

    private sealed class FakeLauncher : IDesktopLauncher
    {
        public string? Link { get; private set; }
        public Exception? Error { get; init; }

        public void OpenLink(string link)
        {
            if (Error is not null) throw Error;
            Link = link;
        }
    }
}
