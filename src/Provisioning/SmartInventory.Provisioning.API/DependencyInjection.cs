using Asp.Versioning;
using FluentValidation;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using SmartInventory.Provisioning.API.Authorization;
using SmartInventory.Provisioning.API.Services;
using SmartInventory.Provisioning.API.Settings;
using SmartInventory.Provisioning.API.Validators;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;
using SmartInventory.Provisioning.Observability;
using System.Reflection;
using System.Threading.RateLimiting;
using SmartInventory.Provisioning.Jobs;

namespace SmartInventory.Provisioning.API
{
    public static class DependencyInjection
    {

        public static IServiceCollection AddApiDepedencies(this IServiceCollection services, IConfiguration configuration)
        {
            
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                    .AddMicrosoftIdentityWebApi(configuration.GetSection("Authentication"));

            services.AddApiVersioningConfig();
            services.AddCorsPolicy(configuration);
            services.AddOpenTelemetry(configuration);
            services.AddRateLimiterConfig(configuration);

            services.AddHealthChecks();

            services.AddValidatorsFromAssembly(typeof(CreateTenantRequestValidator).Assembly);
            services.AddHttpContextAccessor();

            services.AddScoped<ILinkService, LinkService>();
            services.AddScoped<ICurrentUserService, CurrentUserService>();

            services.AddHangfireServerDependencies(configuration);

            services.AddAuthorizationConfiguration(configuration);
            // Loaded here, not on first use, so an invalid file stops the startup.
            services.AddSingleton(FeatureMapping.Load(FeatureMapping.DefaultPath));

            return services;
        }

        public static IServiceCollection AddAuthorizationConfiguration(this IServiceCollection services, IConfiguration config)
        {
            var builder = services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build());

            foreach (var (policyName, roles) in ProvisioningPolicies.RolesByPolicy)
            {
                builder.AddPolicy(policyName, policy => policy.RequireAuthenticatedUser().RequireRole(roles));
            }

            return services;
        }

        public static IServiceCollection AddHangfireServerDependencies(this IServiceCollection services, IConfiguration config) 
        {
            var isOpenApiGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
            if (isOpenApiGeneration)
            {
                return services; // Skip Hangfire server setup during OpenAPI generation
            }

            var hangfireSettings = config.GetSection(HangfireSettings.SectionName).Get<HangfireSettings>() ?? new HangfireSettings();
            if (hangfireSettings.UseInternalServer)
            {
                services.AddProvisioningJobs(config);
                services.AddHangfireServer(options =>
                {
                    options.Queues = new[] { JobQueues.Provisioning, JobQueues.Cleanup, JobQueues.Notifications, JobQueues.Default };
                    options.WorkerCount = Environment.ProcessorCount * 2;
                });
            }

            return services;
        }
        
        public static IServiceCollection AddRateLimiterConfig(
            this IServiceCollection services, IConfiguration config)
        {
            services.AddRateLimiter(options =>
            {
                var rateLimitingSettings = config.GetSection(RateLimitingSettings.SectionName).Get<RateLimitingSettings>() ?? new RateLimitingSettings();

                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Global sliding window — general API protection
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetSlidingWindowLimiter(clientIp, _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimitingSettings.GlobalPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,   // splits the window into 6 x 10-second segments
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 10
                    });
                });

                // Named policy for write operations (POST/PUT/DELETE)
                options.AddPolicy("WriteOperations", context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimitingSettings.WriteOperationsPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 2
                    });
                });

                // Stricter policy for auth endpoints
                options.AddPolicy("AuthEndpoints", context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimitingSettings.AuthEndpointsPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0   // no queuing — reject immediately
                    });
                });

                // Optional: customize the 429 response body
                options.OnRejected = async (context, cancellationToken) =>
                {
                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    context.HttpContext.Response.ContentType = "application/json";

                    var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfterValue)
                        ? (int)retryAfterValue.TotalSeconds
                        : 60;

                    context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString();

                    await context.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        type = "https://tools.ietf.org/html/rfc6585#section-4",
                        title = "Too Many Requests",
                        status = 429,
                        retryAfterSeconds = retryAfter
                    }, cancellationToken);
                };
            });

            return services;
        }

        private static IServiceCollection AddCorsPolicy(this IServiceCollection services, IConfiguration config) 
        {
            var corsSettings = config.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();

            services.AddCors(options =>
            {
                options.AddPolicy("DefaultCors", policy =>
                {
                    policy
                        .WithOrigins(corsSettings.AllowedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials(); // Remove this if you don't need cookies/auth headers
                });

                // Strict policy for sensitive endpoints
                options.AddPolicy("StrictCors", policy =>
                {
                    policy
                        .WithOrigins(corsSettings.AllowedOrigins)
                        .WithHeaders("Content-Type", "Authorization")
                        .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH");
                });
            });

            return services;
        }

        public static IServiceCollection AddApiVersioningConfig(
            this IServiceCollection services)
        {
            services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

            return services;
        }


        public static IServiceCollection AddOpenTelemetry(this IServiceCollection services, IConfiguration config)
        {
            var openTelemetrySettings = config.GetSection(OpenTelemetrySettings.SectionName)
                .Get<OpenTelemetrySettings>() ?? new OpenTelemetrySettings();

            var appSettings = config.GetSection(AppSettings.SectionName)
                                    .Get<AppSettings>() ?? new AppSettings();


            services.AddOpenTelemetry()
                .ConfigureResource(r => r
                    .AddService(serviceName: appSettings.AppName,
                                serviceVersion: appSettings.AppVersion))
                .WithTracing(tp => tp
                    .AddSource(Telemetry.ActivitySourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddOtlpExporter(o => o.Endpoint =
                        new Uri(openTelemetrySettings.OtlpEndpoint)));

            services.AddSingleton<TextMapPropagator>(new TraceContextPropagator());
            return services;
        }
    }
}
