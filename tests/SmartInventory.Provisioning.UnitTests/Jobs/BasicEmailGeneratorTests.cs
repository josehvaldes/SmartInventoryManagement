using FluentAssertions;
using SmartInventory.Domain.Identity;
using SmartInventory.Provisioning.Jobs.Email;
using Xunit;

namespace SmartInventory.Provisioning.UnitTests.Jobs
{
    public sealed class BasicEmailGeneratorTests : IDisposable
    {
        private static readonly DateTime ExpiresAt = new(2026, 12, 17, 12, 30, 0, DateTimeKind.Utc);
        private readonly string _templatesDirectory = Path.Combine(Path.GetTempPath(), "email-templates-" + Guid.NewGuid().ToString("N"));
        private readonly TenantRequest _request =
            TenantRequest.Create("Contoso", "contoso", "John Doe", "john@contoso.com", "1234567890");

        public BasicEmailGeneratorTests()
        {
            Directory.CreateDirectory(_templatesDirectory);
        }

        [Fact]
        public void Should_ReplaceAllPlaceholders_When_GeneratingInvitation()
        {
            WriteTemplate(BasicEmailGenerator.InvitationTemplateFile,
                "Hi {{OwnerName}}, {{TenantName}}: {{ActivationUrl}} until {{ExpiresAt}}.\n{{PoliciesAndConditions}}");
            WriteTemplate(BasicEmailGenerator.PoliciesAndConditionsFile, "# Policies:\nBe nice.");
            var generator = new BasicEmailGenerator(_templatesDirectory);

            var message = generator.GenerateTenantInvitation(_request, "http://ui/provisioning?code=abc", ExpiresAt);

            message.To.Should().Be("john@contoso.com");
            message.Subject.Should().Be("Your Contoso invitation");
            message.Body.Should().Be(
                "Hi John Doe, Contoso: http://ui/provisioning?code=abc until 2026-12-17 12:30 UTC.\n# Policies:\nBe nice.");
        }

        [Fact]
        public void Should_ReadTemplatesOnEveryEmail_When_TemplateChanges()
        {
            WriteTemplate(BasicEmailGenerator.InvitationTemplateFile, "First {{OwnerName}}");
            WriteTemplate(BasicEmailGenerator.PoliciesAndConditionsFile, string.Empty);
            var generator = new BasicEmailGenerator(_templatesDirectory);
            generator.GenerateTenantInvitation(_request, "url", ExpiresAt);

            WriteTemplate(BasicEmailGenerator.InvitationTemplateFile, "Second {{OwnerName}}");
            var message = generator.GenerateTenantInvitation(_request, "url", ExpiresAt);

            message.Body.Should().Be("Second John Doe");
        }

        [Fact]
        public void Should_ThrowWithPath_When_TemplateIsMissing()
        {
            var generator = new BasicEmailGenerator(_templatesDirectory);

            var act = () => generator.GenerateTenantInvitation(_request, "url", ExpiresAt);

            act.Should().Throw<FileNotFoundException>()
                .WithMessage($"*{BasicEmailGenerator.InvitationTemplateFile}*");
        }

        [Fact]
        public void Should_LeaveNoPlaceholders_When_UsingDeployedTemplates()
        {
            // The real templates are copied next to the binaries, including this test project's output.
            var generator = new BasicEmailGenerator(BasicEmailGenerator.DefaultTemplatesDirectory);

            var message = generator.GenerateTenantInvitation(_request, "http://ui/provisioning?code=abc", ExpiresAt);

            message.Body.Should().NotContain("{{").And.Contain("http://ui/provisioning?code=abc").And.Contain("# Policies:");
        }

        public void Dispose()
        {
            Directory.Delete(_templatesDirectory, recursive: true);
        }

        private void WriteTemplate(string fileName, string content) =>
            File.WriteAllText(Path.Combine(_templatesDirectory, fileName), content);
    }
}
