using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Auth;
using ShopManagement.Api.Features.Catalog;
using ShopManagement.Api.Features.Inventory;
using ShopManagement.Api.Features.Customers;
using ShopManagement.Api.Features.Dashboard;
using ShopManagement.Api.Features.Documents;
using ShopManagement.Api.Features.Expenses;
using ShopManagement.Api.Features.Notifications;
using ShopManagement.Api.Features.Products;
using ShopManagement.Api.Features.Sales;
using ShopManagement.Api.Features.Purchasing;
using ShopManagement.Api.Features.Reports;
using ShopManagement.Api.Features.Shared;
using ShopManagement.Api.Features.Shared.Auditing;
using ShopManagement.Api.Features.Shared.Configuration;
using ShopManagement.Api.Features.Shared.Http;
using ShopManagement.Api.Features.Users;

// Optional backend/.env for local runs (backend/.env.example); real environment variables win.
DotEnvFile.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddSharedServices(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));

builder.Services.AddAuthFeature(builder.Configuration);
builder.Services.AddUsersFeature();
builder.Services.AddCatalogFeature();
builder.Services.AddProductsFeature();
builder.Services.AddInventoryFeature();
builder.Services.AddPurchasingFeature();
builder.Services.AddCustomersFeature();
builder.Services.AddSalesFeature();
builder.Services.AddNotificationsFeature();
builder.Services.AddExpensesFeature();
builder.Services.AddDocumentsFeature();
builder.Services.AddDashboardFeature();
builder.Services.AddReportsFeature();

// FR-SEC-01: every endpoint needs a signed-in user unless marked [AllowAnonymous]
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// FR-SEC-26: limit login attempts and public QR lookups per client IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("public", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
// Always allow the deployed web app even when hosting environment variables replace config arrays.
allowedOrigins = allowedOrigins
    .Append("https://shop-management-1-ayqw.onrender.com")
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition"));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
else
{
    // In dev the frontend calls the plain-HTTP endpoint; redirecting would break fetch().
    app.UseHttpsRedirection();
    app.UseHsts();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapGet("/health", async (AppDbContext db) =>
    await db.Database.CanConnectAsync() ? Results.Ok(new { status = "Healthy" }) : Results.Json(new { status = "Unhealthy" }, statusCode: 503))
    .AllowAnonymous();

app.Run();
