using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using flcdrg.Aspire.Hosting.Sql.Commands.VsCode;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace flcdrg.Aspire.Hosting.Sql.Commands.VsCode.Tests;

public class SqlPasswordCommandTests
{
    [Theory]
    [InlineData("")]
    [InlineData(";Authentication=Sql Password")]
    public async Task Execute_ReturnsExactPasswordInImmediatelyDisplayedText(string authentication)
    {
        var result = await Execute("Server=local;Password=\"  p;+&=?  \"" + authentication);

        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("  p;+&=?  ", result.Data.Value);
        Assert.Equal(CommandResultFormat.Text, result.Data.Format);
        Assert.True(result.Data.DisplayImmediately);
        Assert.DoesNotContain("p;+&=?", result.Message);
    }

    [Theory]
    [InlineData("Server=local")]
    [InlineData("Server=local;Password=")]
    [InlineData("Server=local;Integrated Security=true;Password=secret")]
    [InlineData("Server=local;Authentication=Active Directory Default;Password=secret")]
    [InlineData("Server=local;Authentication=Active Directory Service Principal;Password=secret")]
    public async Task Execute_RejectsMissingPasswordAndNonSqlCredentials(string value)
    {
        var result = await Execute(value);
        Assert.False(result.Success);
        Assert.Contains("No SQL-login password", result.Message);
        Assert.Null(result.Data);
        Assert.DoesNotContain("secret", result.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Execute_MissingConnectionDetailsReturnsActionableFailure(string? value)
    {
        var result = await Execute(value);
        Assert.False(result.Success);
        Assert.Contains("unavailable", result.Message);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task Execute_MalformedConnectionDoesNotLeakInput()
    {
        var result = await Execute("secret");
        Assert.False(result.Success);
        Assert.DoesNotContain("secret", result.Message);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task Execute_ResolutionFailureDoesNotLeakException()
    {
        var result = await new SqlPasswordCommand(new TestResource { Error = new Exception("secret") })
            .ExecuteAsync(Context(TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.DoesNotContain("secret", result.Message);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task Execute_CancellationReturnsNoPassword()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var resource = new TestResource { Value = "Server=local;Password=secret" };
        var result = await new SqlPasswordCommand(resource).ExecuteAsync(Context(cancellation.Token));
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.False(resource.Resolved);
    }

    [Fact]
    public void Registration_AddsPasswordCommandToAllFourTypes()
    {
        var app = DistributedApplication.CreateBuilder();
        var sql = app.AddSqlServer("sql").WithSqlConnectCommand();
        var db = sql.AddDatabase("db").WithSqlConnectCommand();
        var azure = app.AddAzureSqlServer("azure").WithSqlConnectCommand();
        var azureDb = azure.AddDatabase("azure-db").WithSqlConnectCommand();
        foreach (var resource in new IResource[] { sql.Resource, db.Resource, azure.Resource, azureDb.Resource })
        {
            var commands = resource.Annotations.OfType<ResourceCommandAnnotation>().ToArray();
            Assert.Equal(2, commands.Length);
            Assert.Single(commands, c => c.Name == "connect-vscode-mssql");
            Assert.NotNull(Assert.Single(commands, c => c.Name == "copy-sql-password").UpdateState);
        }
    }

    [Fact]
    public void State_EnablesRunningSqlAndDisablesEntraOnlyAzure()
    {
        var app = DistributedApplication.CreateBuilder();
        var sql = app.AddSqlServer("sql");
        var db = sql.AddDatabase("db");
        var azure = app.AddAzureSqlServer("azure");
        var azureDb = azure.AddDatabase("azure-db");
        Assert.Equal(ResourceCommandState.Enabled, State(sql.Resource, KnownResourceStates.Running));
        Assert.Equal(ResourceCommandState.Enabled, State(db.Resource, KnownResourceStates.Running));
        Assert.Equal(ResourceCommandState.Disabled, State(azure.Resource, KnownResourceStates.Running));
        Assert.Equal(ResourceCommandState.Disabled, State(azureDb.Resource, KnownResourceStates.Running));

        azure.RunAsContainer();
        Assert.Equal(ResourceCommandState.Enabled, State(azure.Resource, KnownResourceStates.Running));
        Assert.Equal(ResourceCommandState.Enabled, State(azureDb.Resource, KnownResourceStates.Running));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Starting")]
    [InlineData("NotStarted")]
    [InlineData("Exited")]
    public void State_DisablesNotReadyResources(string? state)
    {
        var app = DistributedApplication.CreateBuilder();
        Assert.Equal(ResourceCommandState.Disabled, State(app.AddSqlServer("sql").Resource, state));
    }

    private static ResourceCommandState State(IResourceWithConnectionString resource, string? state) =>
        new SqlPasswordCommand(resource).UpdateState(new UpdateCommandStateContext
        {
            Services = new ServiceCollection().BuildServiceProvider(),
            ResourceSnapshot = new CustomResourceSnapshot { ResourceType = "SQL", Properties = [], State = state }
        });

    private static Task<ExecuteCommandResult> Execute(string? value) =>
        new SqlPasswordCommand(new TestResource { Value = value }).ExecuteAsync(Context(TestContext.Current.CancellationToken));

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
        public string? Value { get; init; }
        public Exception? Error { get; init; }
        public bool Resolved { get; private set; }
        public ReferenceExpression ConnectionStringExpression => ReferenceExpression.Create($"{Value}");
        public ValueTask<string?> GetConnectionStringAsync(CancellationToken cancellationToken = default)
        {
            Resolved = true;
            return Error is null ? ValueTask.FromResult(Value) : ValueTask.FromException<string?>(Error);
        }
    }
}
