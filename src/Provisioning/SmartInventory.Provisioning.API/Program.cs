using Microsoft.EntityFrameworkCore;
using Serilog;
using SmartInventory.Common.Logging;
using SmartInventory.Identity.Infrastructure;
using SmartInventory.Identity.Infrastructure.Data.Context;
using SmartInventory.Provisioning.API;
using SmartInventory.Provisioning.API.Configuration;
using SmartInventory.Provisioning.API.Endpoints;
using SmartInventory.Provisioning.API.Hangfire;
using SmartInventory.Provisioning.API.Mappings;
using SmartInventory.Provisioning.API.Middleware;
using SmartInventory.Provisioning.API.Settings;
using SmartInventory.Provisioning.Application;
using SmartInventory.Provisioning.Infrastructure;
using SmartInventory.Provisioning.Observability;


MappingConfig.RegisterMappings();

var builder = WebApplication.CreateBuilder(args);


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

builder.Host.UseSerilog();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpPipeline();

builder.Services.AddOpenApi();
builder.Services.AddApiDepedencies(builder.Configuration);
builder.Services.AddApplicationDependencies(builder.Configuration);
builder.Services.AddIdentityInfrastructure(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();
// Configure the HTTP request pipeline.
app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseSerilogRequestLogging();
// Before the rate limiter: otherwise a 429 has no CORS headers and the UI sees a network error.
app.UseCors("DefaultCors");
app.UseRateLimiter();

app.UseAuthentication(); //  Add authentication middleware
app.UseAuthorization();

app.MapApiEndpoints(); // Map the endpoints
app.AddPrometheusMapping(); // Add Prometheus metrics mapping
app.ConfigureHangfireDashboard(); // Configure Hangfire dashboard

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var authDb = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    await authDb.Database.MigrateAsync();
}

app.Run();

public partial class Program { } // For integration testing