using InventoryManagementSystem.API.Authorization;
using InventoryManagementSystem.API.Development;
using InventoryManagementSystem.Business.Analytics.Services;
using InventoryManagementSystem.Business.Assistant.Services;
using InventoryManagementSystem.Business.Assistant.Tools;
using InventoryManagementSystem.Business.AuditLogs.Services;
using InventoryManagementSystem.Business.Authentication;
using InventoryManagementSystem.Business.Authentication.Services;
using InventoryManagementSystem.Business.Brands.Services;
using InventoryManagementSystem.Business.Categories.Services;
using InventoryManagementSystem.Business.Customers.Services;
using InventoryManagementSystem.Business.Forecasting.Services;
using InventoryManagementSystem.Business.Products.Services;
using InventoryManagementSystem.Business.PurchaseOrders.Services;
using InventoryManagementSystem.Business.Replenishment.Services;
using InventoryManagementSystem.Business.SalesOrders.Services;
using InventoryManagementSystem.Business.StockCounting.Services;
using InventoryManagementSystem.Business.StockMovements.Services;
using InventoryManagementSystem.Business.SupplierProducts.Services;
using InventoryManagementSystem.Business.Suppliers.Capabilities.Services;
using InventoryManagementSystem.Business.Suppliers.Services;
using InventoryManagementSystem.Business.Suppliers.Stock.Services;
using InventoryManagementSystem.Business.UnitOfMeasures.Services;
using InventoryManagementSystem.Business.WarehouseAssignments.Services;
using InventoryManagementSystem.Business.Warehouses.Restrictions.Services;
using InventoryManagementSystem.Business.Warehouses.Services;
using InventoryManagementSystem.DataAccess.Enums;
using InventoryManagementSystem.DataAccess.Identity;
using InventoryManagementSystem.DataAccess.Identity.Seeding;
using InventoryManagementSystem.DataAccess.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

var seedDevelopmentUsers = args.Contains(DevelopmentTestUserCommand.Flag, StringComparer.Ordinal);
var rollback = false;
if (seedDevelopmentUsers)
{
    rollback = args is [DevelopmentTestUserCommand.Flag, "--rollback"];
    if (!rollback && args is not [DevelopmentTestUserCommand.Flag])
    {
        Console.Error.WriteLine("Usage: --seed-development-users [--rollback]");
        Environment.ExitCode = 1;
        return;
    }
}

var builder = WebApplication.CreateBuilder(seedDevelopmentUsers ? [] : args);

if (seedDevelopmentUsers)
{
    if (!DevelopmentTestUserCommand.IsDevelopment(builder.Environment))
    {
        Console.Error.WriteLine("Test user provisioning requires Development.");
        Environment.ExitCode = 1;
        return;
    }

    if (!DevelopmentTestUserCommand.IsLocalDemoConnection(builder.Configuration.GetConnectionString("DefaultConnection")))
    {
        Console.Error.WriteLine("Test user provisioning requires the local SQL Server demo database.");
        Environment.ExitCode = 1;
        return;
    }

    // The command reports sanitized errors directly, including database failures.
    builder.Logging.ClearProviders();
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'DefaultConnection' was not configured. Set ConnectionStrings__DefaultConnection via environment variables or Development configuration.");
}

builder.Services.AddSingleton<SqlConnectionRetryInterceptor>();

builder.Services.AddDbContext<ApplicationIdentityDbContext>((serviceProvider, options) =>
    options.UseSqlServer(connectionString)
        .AddInterceptors(serviceProvider.GetRequiredService<SqlConnectionRetryInterceptor>()));

builder.Services.AddDbContext<InventoryDbContext>((serviceProvider, options) =>
    options.UseSqlServer(connectionString)
        .AddInterceptors(serviceProvider.GetRequiredService<SqlConnectionRetryInterceptor>()));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationIdentityDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredUniqueChars = 1;

    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

    options.User.RequireUniqueEmail = true;
});

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection(JwtSettings.SectionName));

JwtSettings jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName)
    .Get<JwtSettings>() ?? throw new InvalidOperationException("JWT settings were not configured.");
if (string.IsNullOrWhiteSpace(jwtSettings.SigningKey))
{
    throw new InvalidOperationException(
        "JWT SigningKey was not configured. Set Jwt__SigningKey via user secrets or environment variables.");
}

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =JwtBearerDefaults.AuthenticationScheme;

    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,

                ValidateAudience = true,
                ValidAudience = jwtSettings.Audience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(
                        jwtSettings.SigningKey)),

                ValidateLifetime = true,

                ClockSkew = TimeSpan.Zero
            };
    });

builder.Services.AddScoped<IdentitySeeder>();
builder.Services.AddScoped<DevelopmentTestUserSeeder>();
builder.Services.AddScoped<JwtTokenGenerator>();
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<BrandService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<IUnitOfMeasureService, UnitOfMeasureService>();
builder.Services.AddScoped<UnitOfMeasureService>();
builder.Services.AddScoped<SkuGenerator>();
builder.Services.AddScoped<WarehouseService>();
builder.Services.AddScoped<WarehouseCodeGenerator>();
builder.Services.AddScoped<IWarehouseAssignmentService, WarehouseAssignmentService>();
builder.Services.AddScoped<IWarehouseRestrictionService, WarehouseRestrictionService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<ISupplierCapabilityService, SupplierCapabilityService>();
builder.Services.AddScoped<ISupplierStockService, SupplierStockService>();
builder.Services.AddScoped<ISupplierProductService, SupplierProductService>();
builder.Services.AddScoped<PurchaseOrderNumberGenerator>();
builder.Services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
builder.Services.AddScoped<IPurchaseOrderLineService, PurchaseOrderLineService>();
builder.Services.AddScoped<SalesOrderNumberGenerator>();
builder.Services.AddScoped<ISalesOrderService, SalesOrderService>();
builder.Services.AddScoped<ISalesOrderLineService, SalesOrderLineService>();
builder.Services.AddScoped<IStockMovementService, StockMovementService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IStockCountService, StockCountService>();
builder.Services.AddScoped<IReplenishmentService, ReplenishmentService>();
builder.Services.AddHttpClient<IOpenRouterClient, OpenRouterClient>(client =>
{
    client.BaseAddress = new Uri("https://openrouter.ai/api/v1/");
    client.Timeout = TimeSpan.FromSeconds(75);
});
builder.Services.AddScoped<IAssistantTool, GetProductsTool>();
builder.Services.AddScoped<IAssistantTool, GetWarehouseInventoryTool>();
builder.Services.AddScoped<IAssistantTool, GetLowStockAndReplenishmentTool>();
builder.Services.AddScoped<IAssistantTool, GetStockMovementsTool>();
builder.Services.AddScoped<IAssistantTool, GetPurchaseOrdersTool>();
builder.Services.AddScoped<IAssistantTool, GetSalesOrdersTool>();
builder.Services.AddScoped<IAssistantTool, GetStockCountsTool>();
builder.Services.AddScoped<IAssistantTool, GetAuditLogsTool>();
builder.Services.AddScoped<IAssistantTool, GetDemandForecastsTool>();
builder.Services.AddScoped<IAssistantTool, PreparePurchaseOrderProposalTool>();
builder.Services.AddScoped<IAssistantTool, PrepareSalesOrderProposalTool>();
builder.Services.AddScoped<InventoryManagementSystem.Business.PurchaseOrders.Agent.PurchaseOrderProposalService>();
builder.Services.AddScoped<InventoryManagementSystem.Business.PurchaseOrders.Agent.PurchaseOrderProposalPlanner>();
builder.Services.AddScoped<InventoryManagementSystem.Business.SalesOrders.Agent.SalesOrderProposalService>();
builder.Services.AddScoped<InventoryManagementSystem.Business.WarehouseAssignments.Services.WarehouseAccess>();
builder.Services.AddScoped<InventoryManagementSystem.Business.Users.Services.UserManagementService>();
builder.Services.AddDataProtection();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAssistantToolRegistry, AssistantToolRegistry>();
builder.Services.AddScoped<IAssistantService, AssistantService>();
builder.Services.AddScoped<IForecastingService, ForecastingService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuthorizationHandler, WarehouseRoleHandler>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // This makes Swagger and Postman show "Manager" instead of 2
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});
builder.Services.AddHealthChecks();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

int authPermitPerMinute = builder.Configuration.GetValue<int?>("RateLimiting:AuthPermitPerMinute") ?? 20;
int aiPermitPerMinute = builder.Configuration.GetValue<int?>("RateLimiting:AiPermitPerMinute") ?? 15;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            status = StatusCodes.Status429TooManyRequests,
            message = "Too many requests. Please wait a moment and try again."
        }, token);
    };

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("ai", httpContext =>
    {
        string? userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? httpContext.User.FindFirst("sub")?.Value;
        string key = !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: key,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = aiPermitPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description ="Enter the JWT access token."
        });

    options.AddSecurityRequirement(
        new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireWarehouseManager", policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new WarehouseRoleRequirement(WarehouseAssignmentRole.Manager)));

    options.AddPolicy("RequireWarehouseSupervisor", policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new WarehouseRoleRequirement(WarehouseAssignmentRole.Supervisor)));

    options.AddPolicy("RequireWarehouseEmployee", policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new WarehouseRoleRequirement(WarehouseAssignmentRole.Employee)));
});

var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins")
    .GetChildren()
    .Select(c => c.Value)
    .Where(v => !string.IsNullOrWhiteSpace(v))
    .Select(v => v!.Trim().TrimEnd('/'))
    .ToList();

string? rawOrigins = builder.Configuration["Cors:AllowedOrigins"];
if (!string.IsNullOrWhiteSpace(rawOrigins))
{
    configuredOrigins.AddRange(
        rawOrigins.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(o => o.TrimEnd('/')));
}

if (configuredOrigins.Count == 0 && builder.Environment.IsDevelopment())
{
    configuredOrigins.Add("http://localhost:5173");
    configuredOrigins.Add("http://localhost:3000");
}

string[] allowedOrigins = configuredOrigins.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactFrontend", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

if (seedDevelopmentUsers)
{
    Environment.ExitCode = await DevelopmentTestUserCommand.RunAsync(app, rollback);
    await app.DisposeAsync();
    return;
}

using (IServiceScope scope = app.Services.CreateScope())
{
    IdentitySeeder seeder =
        scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

    IConfiguration configuration =
        scope.ServiceProvider.GetRequiredService<IConfiguration>();

    string adminEmail =
        configuration["InitialAdmin:Email"]
        ?? throw new InvalidOperationException(
            "Initial Admin email was not configured.");

    string adminPassword =
        configuration["InitialAdmin:Password"]
        ?? throw new InvalidOperationException(
            "Initial Admin password was not configured.");

    string adminFullName =
        configuration["InitialAdmin:FullName"]
        ?? throw new InvalidOperationException(
            "Initial Admin full name was not configured.");

    using var startupCts = CancellationTokenSource.CreateLinkedTokenSource(app.Lifetime.ApplicationStopping);
    startupCts.CancelAfter(TimeSpan.FromSeconds(85));

    await seeder.SeedAsync(
        adminEmail,
        adminPassword,
        adminFullName,
        startupCts.Token);
}

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                status = StatusCodes.Status500InternalServerError,
                title = "An unexpected error occurred."
            });
        });
    });
    app.UseHsts();
}

app.UseResponseCompression();
app.UseCors("AllowReactFrontend");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();
app.Run();
public partial class Program { }
