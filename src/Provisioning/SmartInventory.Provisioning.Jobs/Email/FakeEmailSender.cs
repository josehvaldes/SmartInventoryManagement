using Microsoft.Extensions.Logging;
using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Common.Models;

namespace SmartInventory.Provisioning.Jobs.Email
{
    // Testing only: nothing is sent, the email is written to the logs.
    // The body contains the raw activation code, which is acceptable for a fake sender only.
    public class FakeEmailSender(ILogger<FakeEmailSender> logger) : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            logger.LogInformation("Fake email to {To}. Subject: {Subject}{NewLine}{Body}",
                message.To, message.Subject, Environment.NewLine, message.Body);
            return Task.CompletedTask;
        }
    }
}
