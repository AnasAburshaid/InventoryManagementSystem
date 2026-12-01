using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace InventoryManagementSystem.API.Development;

internal static class DevelopmentTestUserCommand
{
    public const string Flag = "--seed-development-users";

    public static bool IsDevelopment(IHostEnvironment environment) =>
        environment.IsDevelopment() &&
        IsUnsetOrDevelopment("ASPNETCORE_ENVIRONMENT") &&
        IsUnsetOrDevelopment("DOTNET_ENVIRONMENT");

    private static bool IsUnsetOrDevelopment(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrEmpty(value) || string.Equals(value, Environments.Development, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly HashSet<string> LocalDataSources = new(StringComparer.OrdinalIgnoreCase)
    {
        ".",
        "localhost",
        "lpc:localhost",
        "(local)",
        "127.0.0.1"
    };

    public static bool IsLocalDemoConnection(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;

        try
        {
            var connection = new SqlConnectionStringBuilder(connectionString);
            return LocalDataSources.Contains(connection.DataSource) &&
                   string.Equals(connection.InitialCatalog, "InventoryWarehouseManagementDB", StringComparison.OrdinalIgnoreCase) &&
                   connection.IntegratedSecurity && string.IsNullOrEmpty(connection.AttachDBFilename) &&
                   string.IsNullOrEmpty(connection.FailoverPartner);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static async Task<int> RunAsync(WebApplication app, bool rollback)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var identity = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            inventory.Database.SetDbConnection(identity.Database.GetDbConnection(), contextOwnsConnection: false);
            await using var transaction = await identity.Database.BeginTransactionAsync();
            await inventory.Database.UseTransactionAsync(transaction.GetDbTransaction());

            await identity.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock
                    @Resource = N'InventoryManagementSystem.DevelopmentTestUsers',
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0
                    THROW 51000, 'Could not lock development test user provisioning.', 1;
                """);

            if (!await inventory.StockMovements.AnyAsync(row =>
                    row.Type == StockMovementType.Sale && row.ReferenceType == "SO-HIST"))
                throw new DevelopmentUserSeedException("The database does not contain the expected demo sales history.");

            var seeder = scope.ServiceProvider.GetRequiredService<DevelopmentTestUserSeeder>();
            var created = await seeder.ProvisionAsync(app.Configuration["DevelopmentTestUsers:Password"] ?? string.Empty);

            if (rollback)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Verified development test user provisioning and rolled back {created} new accounts.");
            }
            else
            {
                await transaction.CommitAsync();
                Console.WriteLine($"Development test user provisioning committed. Created {created} new accounts.");
            }

            return 0;
        }
        catch (DevelopmentUserSeedException exception)
        {
            Console.Error.WriteLine(exception.Message);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Development test user provisioning failed ({exception.GetType().Name}).");
        }

        return 1;
    }
}
