using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagementSystem.Business.Authentication.DTOs;
using InventoryManagementSystem.DataAccess.Entities;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Identity.Seeding;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace InventoryManagementSystem.IntegrationTests;

public sealed class ProfileIntegrationTests
{
    private const string ProfileUrl = "/api/auth/me";

    [Fact]
    public async Task ProfileShowsOnlyTheSignedInUsersAssignmentsAndRequiresAuthentication()
    {
        using var factory = new ProfileFactory();
        var (first, password) = await CreateUserAsync(factory, "first");
        var (second, _) = await CreateUserAsync(factory, "second");
        using var anonymous = factory.CreateClient();
        using var client = await SignInAsync(factory, first.Email!, password);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var firstWarehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Amman", Code = "AMM", IsActive = true };
            var secondWarehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Zarqa", Code = "ZAR", IsActive = true };
            var otherWarehouse = new Warehouse { Id = Guid.NewGuid(), Name = "Irbid", Code = "IRB", IsActive = true };
            db.Warehouses.AddRange(firstWarehouse, secondWarehouse, otherWarehouse);
            db.WarehouseAssignments.AddRange(
                new WarehouseAssignment { UserId = first.Id, WarehouseId = firstWarehouse.Id, Role = WarehouseAssignmentRole.Manager, IsActive = true },
                new WarehouseAssignment { UserId = first.Id, WarehouseId = secondWarehouse.Id, Role = WarehouseAssignmentRole.Employee, IsActive = false },
                new WarehouseAssignment { UserId = second.Id, WarehouseId = otherWarehouse.Id, Role = WarehouseAssignmentRole.Supervisor, IsActive = true });
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(ProfileUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(ProfileUrl,
            new { username = "changed", email = "changed@example.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(ProfileUrl + "/password",
            new { currentPassword = password, newPassword = NewPassword() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(ProfileUrl + "/" + second.Id)).StatusCode);

        var profile = await client.GetFromJsonAsync<JsonElement>(ProfileUrl + "?userId=" + second.Id);
        Assert.Equal(first.UserName, profile.GetProperty("username").GetString());
        Assert.False(profile.GetProperty("hasGlobalAccess").GetBoolean());
        var assignments = profile.GetProperty("warehouseAssignments").EnumerateArray().ToArray();
        Assert.Collection(assignments,
            row => AssertAssignment(row, "Amman", "Manager", true),
            row => AssertAssignment(row, "Zarqa", "Employee", false));

        using var admin = await SignInAsync(factory, ProfileFactory.AdminEmail, factory.AdminPassword);
        var adminProfile = await admin.GetFromJsonAsync<JsonElement>(ProfileUrl);
        Assert.True(adminProfile.GetProperty("hasGlobalAccess").GetBoolean());
        Assert.Empty(adminProfile.GetProperty("warehouseAssignments").EnumerateArray());
    }

    [Fact]
    public async Task AccountUpdateEnforcesUniquenessAndKeepsChangesOnTheCurrentAccount()
    {
        using var factory = new ProfileFactory();
        var (first, password) = await CreateUserAsync(factory, "first");
        var (second, _) = await CreateUserAsync(factory, "second");
        using var client = await SignInAsync(factory, first.Email!, password);
        const string updatedEmail = "new-sign-in@example.test";
        const string updatedName = "new.username";

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = "invalid username", email = first.Email
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = updatedName, email = "invalid"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = second.UserName!.ToUpperInvariant(), email = first.Email
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = updatedName, email = updatedEmail, currentPassword = NewPassword()
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = updatedName, email = second.Email!.ToUpperInvariant(), currentPassword = password
        })).StatusCode);

        var before = await client.GetFromJsonAsync<JsonElement>(ProfileUrl);
        Assert.Equal(first.UserName, before.GetProperty("username").GetString());
        Assert.Equal(first.Email, before.GetProperty("email").GetString());
        Assert.Empty(before.GetProperty("warehouseAssignments").EnumerateArray());

        using var rename = await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = "username.only", email = first.Email, displayName = "  Amman Team Member  "
        });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        var renameResult = await rename.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("username.only", renameResult.GetProperty("profile").GetProperty("username").GetString());
        Assert.Equal("Amman Team Member", renameResult.GetProperty("profile").GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, renameResult.GetProperty("session").ValueKind);

        using var update = await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = updatedName, email = updatedEmail, currentPassword = password,
            userId = second.Id, roles = new[] { "Admin" }
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var result = await update.Content.ReadFromJsonAsync<JsonElement>();
        var session = result.GetProperty("session").Deserialize<LoginResponse>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(first.Id, session.UserId);
        Assert.Empty(session.Roles);
        Assert.Equal(updatedEmail, session.Email);
        Assert.Equal("Amman Team Member", session.FullName);
        using var signedIn = await SignInAsync(factory, updatedEmail, password);
        using var other = factory.Services.CreateScope();
        var users = other.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(updatedName, (await users.FindByIdAsync(first.Id))!.UserName);
        Assert.Equal(second.Email, (await users.FindByIdAsync(second.Id))!.Email);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, first.Email!, password)).StatusCode);
    }

    [Fact]
    public async Task PasswordChangeRequiresTheCurrentPasswordAndIdentityPolicy()
    {
        using var factory = new ProfileFactory();
        var (user, password) = await CreateUserAsync(factory, "member");
        using var client = await SignInAsync(factory, user.Email!, password);
        var newPassword = NewPassword();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ProfileUrl + "/password", new
        {
            currentPassword = NewPassword(), newPassword
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ProfileUrl + "/password", new
        {
            currentPassword = password, newPassword = "short"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(ProfileUrl + "/password", new
        {
            currentPassword = password, newPassword
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, user.Email!, password)).StatusCode);
        using var signedIn = await SignInAsync(factory, user.Email!, newPassword);
    }

    [Fact]
    public async Task StartupPreservesTheAdminAfterAnEmailChange()
    {
        using var factory = new ProfileFactory();
        using var client = await SignInAsync(factory, ProfileFactory.AdminEmail, factory.AdminPassword);
        using var update = await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = "renamed.admin", email = "renamed-admin@example.test", currentPassword = factory.AdminPassword
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var (member, _) = await CreateUserAsync(factory, "member", ProfileFactory.AdminEmail);
        using var scope = factory.Services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await seeder.SeedAsync(ProfileFactory.AdminEmail, factory.AdminPassword, "Integration Admin");

        Assert.Equal("renamed-admin@example.test", Assert.Single(await users.GetUsersInRoleAsync("Admin")).Email);
        Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(member.Id))!, "Admin"));
    }

    [Fact]
    public async Task SharedDemoAccountCannotChangeEmailUsernameDisplayNameOrPassword()
    {
        using var factory = new ProfileFactory();
        var (demoUser, password) = await CreateUserAsync(factory, "user", "user@gmail.com");
        using var client = await SignInAsync(factory, demoUser.Email!, password);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = demoUser.UserName, email = demoUser.Email, displayName = "Changed Name"
        })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = "different.username", email = demoUser.Email, displayName = demoUser.FullName
        })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(ProfileUrl, new
        {
            username = demoUser.UserName, email = "hijacked@example.test", displayName = demoUser.FullName, currentPassword = password
        })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ProfileUrl + "/password", new
        {
            currentPassword = password, newPassword = NewPassword()
        })).StatusCode);

        var profile = await client.GetFromJsonAsync<JsonElement>(ProfileUrl);
        Assert.Equal("user@gmail.com", profile.GetProperty("email").GetString());
        Assert.Equal(demoUser.FullName, profile.GetProperty("displayName").GetString());
    }

    private static void AssertAssignment(JsonElement row, string warehouse, string role, bool active)
    {
        Assert.Equal(warehouse, row.GetProperty("warehouseName").GetString());
        Assert.Equal(role, row.GetProperty("role").GetString());
        Assert.Equal(active, row.GetProperty("isActive").GetBoolean());
    }

    private static string NewPassword() => "Aa1!" + Guid.NewGuid().ToString("N");

    private static async Task<(ApplicationUser User, string Password)> CreateUserAsync(
        ProfileFactory factory, string alias, string? email = null)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = alias, Email = email ?? alias + "@example.test", FullName = alias,
            EmailConfirmed = true, IsActive = true
        };
        var password = NewPassword();
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        return (user, password);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });

    private static async Task<HttpClient> SignInAsync(ProfileFactory factory, string email, string password)
    {
        var client = factory.CreateClient();
        using var response = await LoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    private sealed class ProfileFactory : CustomWebApplicationFactory
    {
        public const string AdminEmail = "integration-admin@example.test";
        public string AdminPassword { get; } = NewPassword();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["InitialAdmin:Email"] = AdminEmail,
                    ["InitialAdmin:Password"] = AdminPassword,
                    ["InitialAdmin:FullName"] = "Integration Admin"
                }));
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services => services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
            }));
        }
    }
}
