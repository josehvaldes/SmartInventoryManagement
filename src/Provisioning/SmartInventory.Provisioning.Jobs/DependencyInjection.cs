using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Jobs;
using SmartInventory.Provisioning.Jobs.Email;
using SmartInventory.Provisioning.Jobs.Settings;

namespace SmartInventory.Provisioning.Jobs
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddProvisioningJobs(this IServiceCollection services, IConfiguration config)
        {
            services.AddOptions<TenantInvitationSettings>()
                .Bind(config.GetSection(TenantInvitationSettings.SectionName))
                .Validate(s => s.TimeToLiveDays > 0, "TenantInvitation:TimeToLiveDays must be greater than 0.")
                .Validate(s => Uri.TryCreate(s.RedirectUrl, UriKind.Absolute, out _),
                    "TenantInvitation:RedirectUrl must be an absolute URL (the provisioning UI base URL).")
                .ValidateOnStart();

            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IEmailGenerator>(_ => new BasicEmailGenerator(BasicEmailGenerator.DefaultTemplatesDirectory));
            services.AddSingleton<IEmailSender, FakeEmailSender>();

            services.AddScoped<IProvisionTenantRequestJob, ProvisionTenantRequestJob>();
            services.AddScoped<IInviteTenantRequestJob, InviteTenantRequestJob>();

            return services;
        }
    }
}
