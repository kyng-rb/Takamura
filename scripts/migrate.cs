#:package Microsoft.Data.SqlClient@7.1.2
#:property PublishAot=false
// Applies the script "dotnet ef migrations script --idempotent" writes to an Azure database (DEC-027):
//   SQL_TOKEN=<Entra token> dotnet run scripts/migrate.cs <server> <database> <script>
// It takes the token instead of looking for an identity: GitHub's machines run in Azure, and theirs is sometimes found first.
// The free database refuses connections while it wakes up, so it tries for about 90 seconds.
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

if (args is not [var server, var database, var script])
{
    Console.Error.WriteLine("usage: migrate.cs <server> <database> <script>");
    return 2;
}

var address = new SqlConnectionStringBuilder
{
    DataSource = $"tcp:{server}.database.windows.net,1433",
    InitialCatalog = database,
    Encrypt = true,
    ConnectTimeout = 100,
    ConnectRetryCount = 9,
    ConnectRetryInterval = 10,
};
await using var connection = new SqlConnection(address.ConnectionString) { AccessToken = Environment.GetEnvironmentVariable("SQL_TOKEN") };
await connection.OpenAsync();

// Closing the connection on a failure undoes the migration that was half way.
foreach (var batch in Regex.Split(await File.ReadAllTextAsync(script), @"^GO\s*$", RegexOptions.Multiline).Where(text => !string.IsNullOrWhiteSpace(text)))
{
    await using var command = new SqlCommand(batch, connection) { CommandTimeout = 300 };
    await command.ExecuteNonQueryAsync();
}

await using var count = new SqlCommand("SELECT COUNT(*) FROM __EFMigrationsHistory", connection);
Console.WriteLine($"{connection.Database}: {await count.ExecuteScalarAsync()} migrations applied");
return 0;
