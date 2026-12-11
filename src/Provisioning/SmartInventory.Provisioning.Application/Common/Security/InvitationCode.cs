using System.Buffers.Text;
using System.Security.Cryptography;

namespace SmartInventory.Provisioning.Application.Common.Security
{
    public static class InvitationCode
    {
        private const int SizeInBytes = 32;

        // 256 random bits, Base64Url-encoded (URL-safe, no padding): 43 characters.
        // High entropy is what makes an unsalted SHA-256 of the code safe to store.
        public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SizeInBytes));
    }
}
