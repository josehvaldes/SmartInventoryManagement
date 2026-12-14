using SmartInventory.Provisioning.Application.Common.Interfaces;
using SmartInventory.Provisioning.Application.Features.TenantInvitations.DTO;

namespace SmartInventory.Provisioning.Application.Features.TenantInvitations.Commands.AcceptTenantInvitation
{
    /// <summary>
    /// The tenant owner accepts the invitation with the raw code from the invitation email (Feature 0002).
    /// </summary>
    public sealed record AcceptTenantInvitationCommand(string Code) : ICommand<AcceptTenantInvitationResultDto>, ISensitiveRequest;
}
