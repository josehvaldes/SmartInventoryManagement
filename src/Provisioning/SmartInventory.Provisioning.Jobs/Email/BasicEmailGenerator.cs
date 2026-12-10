using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Models;

namespace SmartInventory.Provisioning.Jobs.Email
{
    // Plain-text templates with {{Placeholder}} replacement. The templates are files next to the binaries
    // (not embedded) and are read on every email, so they can be edited without recompiling or restarting.
    public class BasicEmailGenerator(string templatesDirectory) : IEmailGenerator
    {
        public const string InvitationTemplateFile = "tenant-invitation-template.txt";
        public const string PoliciesAndConditionsFile = "policy-and-conditions.md";

        public static string DefaultTemplatesDirectory => Path.Combine(AppContext.BaseDirectory, "templates");

        public EmailMessage GenerateTenantInvitation(TenantRequest tenantRequest, string activationUrl, DateTime expiresAt)
        {
            ArgumentNullException.ThrowIfNull(tenantRequest);

            var body = ReadTemplate(InvitationTemplateFile)
                .Replace("{{OwnerName}}", tenantRequest.OwnerName)
                .Replace("{{TenantName}}", tenantRequest.TenantName)
                .Replace("{{ActivationUrl}}", activationUrl)
                .Replace("{{ExpiresAt}}", expiresAt.ToString("yyyy-MM-dd HH:mm 'UTC'"))
                .Replace("{{PoliciesAndConditions}}", ReadTemplate(PoliciesAndConditionsFile));

            return new EmailMessage(tenantRequest.OwnerEmail, $"Your {tenantRequest.TenantName} invitation", body);
        }

        private string ReadTemplate(string fileName)
        {
            var path = Path.Combine(templatesDirectory, fileName);
            if (!File.Exists(path))
            {
                // Fails the job, so Hangfire retries it once the file is restored.
                throw new FileNotFoundException($"Email template not found: {path}", path);
            }
            return File.ReadAllText(path);
        }
    }
}
