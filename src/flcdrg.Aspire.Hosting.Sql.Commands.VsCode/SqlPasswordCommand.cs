using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Microsoft.Data.SqlClient;

namespace flcdrg.Aspire.Hosting.Sql.Commands.VsCode;

internal sealed class SqlPasswordCommand(IResourceWithConnectionString resource)
{
    internal ResourceCommandState UpdateState(UpdateCommandStateContext context)
    {
        var passwordCapable = resource switch
        {
            SqlServerServerResource or SqlServerDatabaseResource => true,
            AzureSqlServerResource server => server.IsContainer,
            AzureSqlDatabaseResource database => database.Parent.IsContainer,
            _ => false
        };
        return passwordCapable && context.ResourceSnapshot.State?.Text == KnownResourceStates.Running
            ? ResourceCommandState.Enabled
            : ResourceCommandState.Disabled;
    }

    internal async Task<ExecuteCommandResult> ExecuteAsync(ExecuteCommandContext context)
    {
        try
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var value = await resource.GetConnectionStringAsync(context.CancellationToken).ConfigureAwait(false);
            context.CancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(value))
            {
                return CommandResults.Failure("The SQL connection details are unavailable. Start the resource and try again.");
            }

            var connection = new SqlConnectionStringBuilder(value);
            if (connection.IntegratedSecurity
                || connection.Authentication is not (SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword)
                || string.IsNullOrEmpty(connection.Password))
            {
                return CommandResults.Failure("No SQL-login password is available for this resource.");
            }

            return CommandResults.Success("SQL password ready. Use Copy in the response dialog.",
                connection.Password, CommandResultFormat.Text, displayImmediately: true);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            return CommandResults.Canceled();
        }
        catch (Exception)
        {
            return CommandResults.Failure("Could not retrieve the SQL password. Check that the resource connection details are available.");
        }
    }
}
