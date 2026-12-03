using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace TicketTracker.Api.Data;

internal static class DatabaseMigration
{
    public static async Task RunAsync(IServiceProvider services, string connectionString, CancellationToken cancellationToken)
    {
        // Prefer the target so a contained database user can run the probe.
        var probe = new SqlConnectionStringBuilder(connectionString)
        {
            ConnectTimeout = 3,
            ConnectRetryCount = 0
        };

        using var readiness = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readiness.CancelAfter(TimeSpan.FromSeconds(90));
        Console.WriteLine("Waiting for SQL Server before applying migrations.");
        try
        {
            while (true)
            {
                try
                {
                    await ProbeAsync(probe.ConnectionString, readiness.Token);
                    break;
                }
                catch (SqlException exception) when (exception.Number is 4060 or 911
                    && !string.Equals(probe.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase))
                {
                    // A fresh local database may need to be created by EF.
                    probe.InitialCatalog = "master";
                }
                catch (SqlException) when (!readiness.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), readiness.Token);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("SQL Server was not ready within 90 seconds. Check the endpoint and credentials.");
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>()
            .Database.MigrateAsync(cancellationToken);
        Console.WriteLine("EF Core migrations are up to date.");
    }

    private static async Task ProbeAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT 1", connection) { CommandTimeout = 3 };
        await command.ExecuteScalarAsync(cancellationToken);
    }
}
