using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

if (builder.Configuration.GetValue("UseAzureSql", false))
{
    var sql = builder.AddAzureSqlServer("sql");
    sql.WithSqlConnectCommand();
    sql.AddDatabase("sample-db").WithSqlConnectCommand();
}
else
{
    var sql = builder.AddSqlServer("sql");
    sql.WithSqlConnectCommand();
    sql.AddDatabase("sample-db").WithSqlConnectCommand(true);
}

builder.Build().Run();
