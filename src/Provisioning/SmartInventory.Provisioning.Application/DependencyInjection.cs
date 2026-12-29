using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Common.Behaviors;
using SmartInventory.Provisioning.Application.Common.Cache;
using SmartInventory.Provisioning.Application.Features.TenantSetup;

namespace SmartInventory.Provisioning.Application
{
    public static class DependencyInjection
    {

        public static IServiceCollection AddApplicationDependencies(
            this IServiceCollection services,
            IConfiguration config)
        {
            services.AddMediatR(cfg => {
                cfg.RegisterServicesFromAssembly(typeof(ApplicationAssemblyMarker).Assembly);
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(UnitOfWorkBehavior<,>));
            });

            services.AddValidatorsFromAssembly(typeof(ValidationBehavior<,>).Assembly);
            services.AddScoped<ICacheKeyFactory, CacheKeyFactory>();
            
            services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
            services.AddScoped<ITenantSetupService, TenantSetupService>();

            services.TryAddSingleton(TimeProvider.System);

            return services;
        }
    }
}
