using System.Globalization;
using Microsoft.Data.SqlClient;

namespace flcdrg.Aspire.Hosting.Sql.Commands.VsCode;

internal static class SqlConnectLinks
{
    private static readonly HashSet<string> SupportedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Data Source", "Initial Catalog", "User ID", "Password", "Integrated Security",
        "Authentication", "Encrypt", "Trust Server Certificate"
    };

    internal static string Create(string connectionString, bool includePassword)
    {
        var connection = new SqlConnectionStringBuilder(connectionString);
        foreach (string key in connection.Keys)
        {
            if (connection.ShouldSerialize(key) && !SupportedKeys.Contains(key))
            {
                throw new UnsupportedSqlConnectionException();
            }
        }

        if (string.IsNullOrWhiteSpace(connection.DataSource))
        {
            throw new ArgumentException("A SQL server is required.");
        }

        var authentication = connection.Authentication switch
        {
            SqlAuthenticationMethod.NotSpecified when connection.IntegratedSecurity => "Integrated",
            SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword when !connection.IntegratedSecurity => "SqlLogin",
            SqlAuthenticationMethod.ActiveDirectoryDefault when !connection.IntegratedSecurity => "ActiveDirectoryDefault",
            SqlAuthenticationMethod.ActiveDirectoryServicePrincipal when !connection.IntegratedSecurity => "ActiveDirectoryServicePrincipal",
            _ => throw new UnsupportedSqlConnectionException()
        };

        var values = new List<KeyValuePair<string, string>>
        {
            new("server", connection.DataSource),
            new("authenticationType", authentication)
        };
        Add(values, "database", connection.InitialCatalog);
        Add(values, "user", connection.UserID);
        if (includePassword)
        {
            Add(values, "password", connection.Password);
        }
        if (connection.ShouldSerialize("Encrypt"))
        {
            var encrypt = connection.Encrypt.ToString() switch
            {
                "True" or "Mandatory" => "Mandatory",
                "False" or "Optional" => "Optional",
                "Strict" => "Strict",
                _ => throw new UnsupportedSqlConnectionException()
            };
            values.Add(new("encrypt", encrypt));
        }

        if (connection.ShouldSerialize("Trust Server Certificate"))
        {
            values.Add(new("trustServerCertificate", connection.TrustServerCertificate.ToString(CultureInfo.InvariantCulture).ToLowerInvariant()));
        }

        return "vscode://ms-mssql.mssql/connect?" + string.Join("&",
            values.Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}"));
    }

    private static void Add(List<KeyValuePair<string, string>> values, string name, string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            values.Add(new(name, value));
        }
    }

}

internal sealed class UnsupportedSqlConnectionException : NotSupportedException;
