using System.Diagnostics;
using Aspire.Hosting.ApplicationModel;

namespace flcdrg.Aspire.Hosting.Sql.Commands.VsCode;

internal sealed class SqlConnectCommand(IResourceWithConnectionString resource, bool includePassword, IDesktopLauncher launcher)
{
    public async Task<ExecuteCommandResult> ExecuteAsync(ExecuteCommandContext context)
    {
        try
        {
            var connectionString = await resource.GetConnectionStringAsync(context.CancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return CommandResults.Failure("The SQL connection details are unavailable. Start the resource and try again.");
            }

            var link = SqlConnectLinks.Create(connectionString, includePassword);
            context.CancellationToken.ThrowIfCancellationRequested();
            launcher.OpenLink(link);
            return CommandResults.Success("VS Code launch requested on the AppHost machine; connection is not confirmed.");
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            return CommandResults.Canceled();
        }
        catch (UnsupportedSqlConnectionException)
        {
            return CommandResults.Failure("The SQL connection uses an unsupported authentication mode or connection option.");
        }
        catch (Exception)
        {
            return CommandResults.Failure("Could not prepare or launch VS Code. Check that the resource is ready and the mssql protocol handler is installed.");
        }
    }
}

internal interface IDesktopLauncher
{
    void OpenLink(string link);
}

internal sealed class DesktopLauncher : IDesktopLauncher
{
    public void OpenLink(string link)
    {
        if (OperatingSystem.IsWindows())
        {
            Start(new ProcessStartInfo(link) { UseShellExecute = true });
            return;
        }

        var executable = OperatingSystem.IsMacOS() ? "open"
            : OperatingSystem.IsLinux() ? "xdg-open"
            : throw new PlatformNotSupportedException();
        var start = new ProcessStartInfo(executable) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(link);
        Start(start);
    }

    private static void Start(ProcessStartInfo start)
    {
        using var process = Process.Start(start) ?? throw new InvalidOperationException();
        if (start.RedirectStandardOutput)
        {
            _ = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
        }
        if (process.WaitForExit(2000) && process.ExitCode != 0)
        {
            throw new InvalidOperationException();
        }
    }
}
