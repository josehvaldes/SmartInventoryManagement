using SmartInventory.Provisioning.Application.Common.Models;

namespace SmartInventory.Provisioning.Application.Common.Interfaces
{
    public interface IEmailSender
    {
        Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
    }
}
