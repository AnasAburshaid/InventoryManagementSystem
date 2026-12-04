using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Identity.Seeding;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public class SqlConnectionResiliencyTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SqlConnectionResiliencyTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void ConnectionOpening_Sync_AttachesRetryProviderToSqlConnection_AndLeavesCommandRetryNull()
    {
        var interceptor = new SqlConnectionRetryInterceptor();
        using var connection = new SqlConnection("Server=localhost;Database=UnusedTestDb;User Id=sa;Password=Unused123!;Encrypt=False;");

        Assert.NotSame(interceptor.RetryProvider, connection.RetryLogicProvider);
        Assert.Equal(1, connection.RetryLogicProvider.RetryLogic.NumberOfTries);

        var result = interceptor.ConnectionOpening(connection, eventData: null!, default);

        Assert.False(result.IsSuppressed);
        Assert.Same(interceptor.RetryProvider, connection.RetryLogicProvider);
        Assert.Equal(SqlConnectionRetryInterceptor.DefaultNumberOfTries, connection.RetryLogicProvider.RetryLogic.NumberOfTries);

        using var command = connection.CreateCommand();
        Assert.NotSame(interceptor.RetryProvider, command.RetryLogicProvider);
        Assert.Equal(1, command.RetryLogicProvider.RetryLogic.NumberOfTries);
    }

    [Fact]
    public async Task ConnectionOpeningAsync_AttachesRetryProviderToSqlConnection_AndLeavesCommandRetryNull()
    {
        var interceptor = new SqlConnectionRetryInterceptor();
        await using var connection = new SqlConnection("Server=localhost;Database=UnusedTestDb;User Id=sa;Password=Unused123!;Encrypt=False;");

        Assert.NotSame(interceptor.RetryProvider, connection.RetryLogicProvider);
        Assert.Equal(1, connection.RetryLogicProvider.RetryLogic.NumberOfTries);

        var result = await interceptor.ConnectionOpeningAsync(connection, eventData: null!, default, CancellationToken.None);

        Assert.False(result.IsSuppressed);
        Assert.Same(interceptor.RetryProvider, connection.RetryLogicProvider);
        Assert.Equal(SqlConnectionRetryInterceptor.DefaultNumberOfTries, connection.RetryLogicProvider.RetryLogic.NumberOfTries);

        await using var command = connection.CreateCommand();
        Assert.NotSame(interceptor.RetryProvider, command.RetryLogicProvider);
        Assert.Equal(1, command.RetryLogicProvider.RetryLogic.NumberOfTries);
    }

    [Fact]
    public async Task ConnectionOpening_NonSqlConnection_DoesNotThrow()
    {
        var interceptor = new SqlConnectionRetryInterceptor();
        await using var connection = new StubDbConnection();

        var syncResult = interceptor.ConnectionOpening(connection, eventData: null!, default);
        var asyncResult = await interceptor.ConnectionOpeningAsync(connection, eventData: null!, default, CancellationToken.None);

        Assert.False(syncResult.IsSuppressed);
        Assert.False(asyncResult.IsSuppressed);
    }

    [Fact]
    public void BothDbContexts_RegisterSingletonInterceptor_AndDisableEfRetryOnFailure()
    {
        var services = new ServiceCollection();
        const string connStr = "Server=localhost;Database=UnusedTestDb;User Id=sa;Password=Unused123!;Encrypt=False;";

        services.AddSingleton<SqlConnectionRetryInterceptor>();
        services.AddDbContext<ApplicationIdentityDbContext>((sp, options) =>
            options.UseSqlServer(connStr)
                .AddInterceptors(sp.GetRequiredService<SqlConnectionRetryInterceptor>()));
        services.AddDbContext<InventoryDbContext>((sp, options) =>
            options.UseSqlServer(connStr)
                .AddInterceptors(sp.GetRequiredService<SqlConnectionRetryInterceptor>()));

        using var provider = services.BuildServiceProvider();
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var interceptor1 = scope1.ServiceProvider.GetRequiredService<SqlConnectionRetryInterceptor>();
        var interceptor2 = scope2.ServiceProvider.GetRequiredService<SqlConnectionRetryInterceptor>();
        Assert.Same(interceptor1, interceptor2);

        var identityDb = scope1.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        var inventoryDb = scope1.ServiceProvider.GetRequiredService<InventoryDbContext>();

        Assert.False(identityDb.Database.CreateExecutionStrategy().RetriesOnFailure);
        Assert.False(inventoryDb.Database.CreateExecutionStrategy().RetriesOnFailure);
    }

    [Fact]
    public async Task IdentitySeeder_PreCancelledToken_ThrowsOperationCanceled_AndLeavesNoPartialData()
    {
        using var provider = BuildInMemoryIdentityProvider();
        using var scope = provider.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
        var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            seeder.SeedAsync("admin@test.local", "StrongPass!123", "Test Admin", cts.Token));

        Assert.Empty(identityDb.Roles);
        Assert.Empty(identityDb.Users);
    }

    [Fact]
    public async Task IdentitySeeder_RepeatedExecution_IsIdempotent()
    {
        using var provider = BuildInMemoryIdentityProvider();
        using var scope = provider.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
        var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await seeder.SeedAsync("admin@test.local", "StrongPass!123", "Test Admin");
        await seeder.SeedAsync("admin@test.local", "StrongPass!123", "Test Admin");

        Assert.Equal(3, await identityDb.Roles.CountAsync());
        Assert.Equal(1, await identityDb.Users.CountAsync());
        var admins = await userManager.GetUsersInRoleAsync("Admin");
        Assert.Single(admins);
    }

    private static ServiceProvider BuildInMemoryIdentityProvider()
    {
        var services = new ServiceCollection();
        string dbName = $"IdentitySeederTest_{Guid.NewGuid():N}";
        services.AddLogging();
        services.AddDbContext<ApplicationIdentityDbContext>(options =>
            options.UseInMemoryDatabase(dbName));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationIdentityDbContext>()
            .AddDefaultTokenProviders();
        services.AddScoped<IdentitySeeder>();
        return services.BuildServiceProvider();
    }

    private sealed class StubDbConnection : DbConnection
    {
        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "Stub";
        public override string DataSource => "Stub";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => ConnectionState.Closed;

        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
    }
}
