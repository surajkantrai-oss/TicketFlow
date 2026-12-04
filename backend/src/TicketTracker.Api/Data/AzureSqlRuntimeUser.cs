using System.Data;
using Microsoft.Data.SqlClient;

namespace TicketTracker.Api.Data;

internal static class AzureSqlRuntimeUser
{
    public static async Task EnsureAsync(string migrationConnection, string password, CancellationToken ct)
    {
        var connection = new SqlConnectionStringBuilder(migrationConnection);
        if (!connection.DataSource.EndsWith(".database.windows.net,1433", StringComparison.OrdinalIgnoreCase)
            || connection.TrustServerCertificate || connection.Encrypt == SqlConnectionEncryptOption.Optional
            || string.IsNullOrWhiteSpace(connection.InitialCatalog) || password.Length is < 24 or > 128)
            throw new InvalidOperationException("Azure SQL runtime setup requires a verified Azure SQL connection and a 24–128 character password.");

        const string user = "ticketflow_runtime";
        await using (var admin = new SqlConnection(connection.ConnectionString))
        {
            await admin.OpenAsync(ct);
            await using var command = admin.CreateCommand();
            // CREATE USER requires a literal password. QUOTENAME escapes the bound value in SQL.
            command.CommandText = """
                IF DATABASE_PRINCIPAL_ID(N'ticketflow_runtime') IS NULL
                BEGIN
                    DECLARE @create nvarchar(300) = N'CREATE USER [ticketflow_runtime] WITH PASSWORD = '
                        + QUOTENAME(@password, NCHAR(39));
                    EXEC sys.sp_executesql @create;
                END;
                GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::dbo.Tickets TO [ticketflow_runtime];
                GRANT SELECT ON OBJECT::dbo.Users TO [ticketflow_runtime];
                GRANT UPDATE ON OBJECT::dbo.Users (PasswordHash, UpdatedAt) TO [ticketflow_runtime];
                """;
            command.Parameters.Add("@password", SqlDbType.NVarChar, 128).Value = password;
            try
            {
                await command.ExecuteNonQueryAsync(ct);
            }
            catch (SqlException)
            {
                throw new InvalidOperationException("Azure SQL runtime principal setup failed. Check database permissions and password policy.");
            }
        }

        connection.UserID = user;
        connection.Password = password;
        connection.Pooling = false;
        await using var runtime = new SqlConnection(connection.ConnectionString);
        try
        {
            await runtime.OpenAsync(ct);
        }
        catch (SqlException)
        {
            throw new InvalidOperationException("Azure SQL runtime credentials were rejected. Existing credentials were preserved.");
        }
        Console.WriteLine("Restricted Azure SQL runtime principal verified.");
    }
}
