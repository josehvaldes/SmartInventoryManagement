
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SmartInventory.Identity.Abstractions.Persistence;
using SmartInventory.Identity.Infrastructure.Data.Context;
using SmartInventory.Provisioning.Application.Common.Jobs;
using SmartInventory.Provisioning.Worker.Settings;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Prometheus;
using SmartInventory.Provisioning.Worker.Observability;
using SmartInventory.Provisioning.Jobs;


namespace SmartInventory.Provisioning.Worker
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddWorkerDependencies(this IServiceCollection services, IConfiguration config)
        {
            //services.AddHostedService<Worker>();
            services.AddHangfireClient(config);
            services.AddHangfireServerHost();
            // Job implementations, their dependencies and the TenantInvitation settings.
            services.AddProvisioningJobs(config);

            services.AddOpenTelemetryDependencies(config);
            services.AddOpenPrometheusDependencies(config);

            return services;
        }

        public static IServiceCollection AddDbContextDependencies(this IServiceCollection services, IConfiguration config)
        {
            services.AddDbContext<IAuthDbContext, AuthDbContext>(options =>
                options.UseSqlServer(config.GetConnectionString("SmartInventoryDb")));
            return services;
        }

        public static IServiceCollection AddHangfireClient(this IServiceCollection services, IConfiguration config)
        {
            services.AddHangfire(configuration => configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(config.GetConnectionString("HangfireDb")));

            return services;
        }

        public static IServiceCollection AddHangfireServerHost(this IServiceCollection services)
        {
            services.AddHangfireServer(o =>
            {
                o.WorkerCount = Environment.ProcessorCount * 2;
                o.Queues = new[] { JobQueues.Provisioning, JobQueues.Notifications, JobQueues.Default };
            });
            return services;
        }


        public static IServiceCollection AddOpenPrometheusDependencies(this IServiceCollection services, IConfiguration config)
        {
            var prometheusSection = config.GetSection(PrometheusSettings.SectionName);
            services.Configure<PrometheusSettings>(prometheusSection);
            var prometheusConfig = prometheusSection.Get<PrometheusSettings>() ?? new PrometheusSettings();

            // Expose /metrics on port 8080 as a standalone Kestrel endpoint.
            services.AddMetricServer(options => options.Port = prometheusConfig.Port);

            // Accessing AppMetrics here ensures all custom metrics are registered
            // with the Prometheus registry on startup, before the first scrape.
            _ = AppMetrics.JobErrors;

            return services;
        }

        public static IServiceCollection AddOpenTelemetryDependencies(this IServiceCollection services, IConfiguration config)
        {
            var appSettings = config.GetSection(AppSettings.SectionName)
                                    .Get<AppSettings>() ?? new AppSettings();

            // OpenTelemetry configuration
            var openTelemetrySection = config.GetSection(OpenTelemetrySettings.SectionName);
            services.Configure<OpenTelemetrySettings>(openTelemetrySection);
            var openTelemetrySettings = openTelemetrySection.Get<OpenTelemetrySettings>() ?? new OpenTelemetrySettings();


            services.AddOpenTelemetry()
                .ConfigureResource(r => r
                    .AddService(serviceName: appSettings.AppName,
                                serviceVersion: appSettings.AppVersion))
                .WithTracing(tp => tp
                    .AddSource(Telemetry.ActivitySourceName)          // DbWriter only
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddOtlpExporter(o => o.Endpoint =
                        new Uri(openTelemetrySettings.OtlpEndpoint)));

            services.AddSingleton<TextMapPropagator>(new TraceContextPropagator());

            return services;
        }
    }
}
