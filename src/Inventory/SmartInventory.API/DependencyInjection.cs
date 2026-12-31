using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using SmartInventory.API.HealthChecks;
using SmartInventory.API.Services;
using SmartInventory.API.Settings;
using SmartInventory.API.Utils;
using SmartInventory.API.Validators;
using SmartInventory.Application.Common.Interfaces;
using SmartInventory.Application.Common.Tenants;
using SmartInventory.Domain.Enums;
using SmartInventory.Infrastructure.Settings;
using SmartInventory.Observability;
using System.Net.Mime;
using System.Text;
using System.Threading.RateLimiting;


namespace SmartInventory.API
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddAPIDependencies(
            this IServiceCollection services, IConfiguration config)
        {
            services.AddVersioningConfig(config);
            services.AddCustomHealthChecks(config);
            services.AddRateLimiterConfig(config);
            services.AddAuthenticationServices(config);
            services.AddOpenTelemetry(config);

            services.AddCors(config);
            services.AddCoreFormConfiguration(config);

            services.AddValidatorsFromAssembly(typeof(CreateProductRequestValidator).Assembly);

            services.AddHttpContextAccessor();
            services.AddScoped<ILinkService, LinkService>();

            services.AddScoped<ICurrentUserService, CurrentUserService>();

            services.Configure<TenantResolutionSettings>(config.GetSection(TenantResolutionSettings.SectionName));
            
            services.AddScoped<TenantContext>();
            services.AddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());            

            return services;
        }

        public static IServiceCollection AddVersioningConfig(
            this IServiceCollection services, IConfiguration config)
        {

            services.AddApiVersioning(options =>
            {
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.ReportApiVersions = true;
                options.ApiVersionReader = ApiVersionReader.Combine(
                    new UrlSegmentApiVersionReader(),   // /api/v1/products
                    new HeaderApiVersionReader("X-Api-Version")); // optional fallback
            }).AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });
            return services;
        }

        public static IServiceCollection AddAuthenticationServices(
            this IServiceCollection services, IConfiguration config)
        {

            var jwt = config.GetSection("JwtSettings").Get<JwtSettings>()
                ?? throw new InvalidOperationException("JwtSettings section is missing from configuration.");

            if (string.IsNullOrWhiteSpace(jwt.Secret))
                throw new InvalidOperationException(
                    "JwtSettings:Secret is not configured. " +
                    "Set it via the environment variable: JwtSettings__Secret");
            if (string.IsNullOrWhiteSpace(jwt.Issuer))
                throw new InvalidOperationException(
                    "JwtSettings:Issuer is not configured. " +
                    "Set it via the environment variable: JwtSettings__Issuer");
            if (string.IsNullOrWhiteSpace(jwt.Audience))
                throw new InvalidOperationException(
                    "JwtSettings:Audience is not configured. " +
                    "Set it via the environment variable: JwtSettings__Audience");

            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero  // no tolerance on expiry
                    };
                });

            services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build())
                .AddPolicy(PolicyConstants.AdminPolicy, p => p.RequireClaim(TenantConstants.TenantRoleClaimType, TenantRole.Admin.ToString()))
                .AddPolicy(PolicyConstants.OperatorPolicy, p => p.RequireClaim(TenantConstants.TenantRoleClaimType, TenantRole.Admin.ToString(), TenantRole.Manager.ToString()))
                .AddPolicy(PolicyConstants.MemberPolicy, p => p.RequireClaim(TenantConstants.TenantRoleClaimType, TenantRole.Admin.ToString(), TenantRole.Manager.ToString(), TenantRole.Member.ToString()));
            return services;
        }

        public static IServiceCollection AddCustomHealthChecks(
            this IServiceCollection services, IConfiguration config)
        {
            services.Configure<MemoryCheckOptions>(config.GetSection("MemoryHealthCheck"));
            services.Configure<DiskCheckOptions>(config.GetSection("DiskHealthCheck"));

            services.AddHealthChecks()
                .AddSqlServer(config.GetConnectionString("SmartInventoryDb") ?? string.Empty, tags: new[] { "ready" })
                .AddRedis(config.GetConnectionString("redis") ?? string.Empty, name: "Redis Cache", tags: new[] { "ready" })
                .AddCheck<MemoryHealthCheck>("memory", tags: new[] { "ready" })
                .AddCheck<DiskHealthCheck>("disk", tags: new[] { "ready" })
                .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "live" });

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

                    var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfterValue)
                        ? (int)retryAfterValue.TotalSeconds
                        : 60;

                    context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString();

                    await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
                    {
                        Type = "https://tools.ietf.org/html/rfc6585#section-4",
                        Title = "Too Many Requests",
                        Status = StatusCodes.Status429TooManyRequests,
                        Extensions = { ["retryAfterSeconds"] = retryAfter }
                    }, options: null, contentType: MediaTypeNames.Application.ProblemJson, cancellationToken);
                };
            });

            return services;
        }

        public static IServiceCollection AddCors(this IServiceCollection services, IConfiguration config)
        {
            {
                var corsSettings = config.GetSection(CorsSettings.SectionName)
                                     .Get<CorsSettings>() ?? new CorsSettings();
                var tenantSettings = config.GetSection(TenantResolutionSettings.SectionName)
                                     .Get<TenantResolutionSettings>() ?? new TenantResolutionSettings();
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
                            .WithHeaders("Content-Type", "Authorization", tenantSettings.SlugHeaderName)
                            .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH");
                    });
                });
                return services;
            }
        }

        public static IServiceCollection AddCoreFormConfiguration(this IServiceCollection services, IConfiguration config) 
        {
            var aspnetcoreSettings = config.GetSection("aspnetcore")
                     .Get<AspnetcoreSettings>() ?? new AspnetcoreSettings();

            services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = aspnetcoreSettings.MultipartBodyLengthLimit;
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
