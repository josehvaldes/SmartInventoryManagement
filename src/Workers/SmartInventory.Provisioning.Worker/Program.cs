using Serilog;
using SmartInventory.Common.Logging;
using SmartInventory.Provisioning.Worker;
using SmartInventory.Provisioning.Worker.Settings;
using SmartInventory.Identity.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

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

builder.Services.AddSerilog();
builder.Services.AddIdentityInfrastructure(builder.Configuration);
builder.Services.AddWorkerDependencies(builder.Configuration);

var host = builder.Build();
host.Run();

public partial class Program { }