using SmartInventory.Domain.Enums;

namespace SmartInventory.Application.Features.Users.DTO
{
    public class TenantUserDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public TenantRole Role { get; set; }
    }
}
