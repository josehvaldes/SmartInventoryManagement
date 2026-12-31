using Microsoft.EntityFrameworkCore;
using Serilog;
using SmartInventory.API;
using SmartInventory.API.Conventions;
using SmartInventory.Common.Logging;
using SmartInventory.API.Mappings;
using SmartInventory.API.Middleware;
using SmartInventory.API.Settings;
using SmartInventory.Application;
using SmartInventory.Infrastructure;
using SmartInventory.Infrastructure.AWS;
using SmartInventory.Infrastructure.Data.Context;
using SmartInventory.Observability;
using SmartInventory.Identity.Infrastructure.Data.Context;
using SmartInventory.Identity.Infrastructure;
using SmartInventory.API.Configurations;
using SmartInventory.API.Hangfire;

MappingConfig.RegisterMappings();

var builder = WebApplication.CreateBuilder(args);
builder.ConfigureKestrel();

// Configure Serilog
builder.Logging.ClearProviders();   // Avoid duplicate logs

var appSettings = builder.Configuration.GetSection(AppSettings.SectionName)
                                    .Get<AppSettings>() ?? new AppSettings();

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("version", appSettings.AppVersion)
    .Enrich.WithProperty("service", appSettings.AppName)
    .Enrich.With<OpenTelemetryEnricher>()
    .WriteTo.Console(new PythonCompatibleJsonFormatter(appSettings.AppName, appSettings.AppVersion))
    .CreateLogger();

builder.Host.UseSerilog();          // Register Serilog

// Add services to the container.

builder.Services.AddControllers(options => options.Conventions.Add(new ErrorResponsesConvention()));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.ConfigureHttpPipeline(); // Configure HTTP pipeline settings

builder.Services.AddOpenApi();

builder.Services.AddIdentityInfrastructure(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddAPIDependencies(builder.Configuration);
builder.Services.AddAWSDependencies(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
app.UseStatusCodePages();           // ProblemDetails body for the errors without one, such as the 401 and 403 of authorization
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseSerilogRequestLogging();     // Enable request logging
app.MapCustomBehaviors(); // Extension method for any custom middleware or behaviors
app.UseRateLimiter();
app.UseCors("DefaultCors");


app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<TenantResolutionMiddleware>(); // Custom middleware for tenant resolution
app.UseMiddleware<TenantContextMiddleware>(); // Custom middleware for tenant context

app.MapControllers();

if (app.Environment.IsDevelopment()) 
{
    using var scope = app.Services.CreateScope();
    var inventoryDb = scope.ServiceProvider.GetRequiredService<SmartInventoryDbContext>();
    var authDb = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

    await authDb.Database.MigrateAsync();
    await inventoryDb.Database.MigrateAsync();    
}

app.AddPrometheusMapping(); // Add Prometheus metrics mapping

app.ConfigureHangfireDashboard(); // Configure Hangfire dashboard
app.Run();


public partial class Program { } // For integration testing