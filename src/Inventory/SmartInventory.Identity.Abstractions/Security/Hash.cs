using System.Security.Cryptography;
using System.Text;

namespace SmartInventory.Identity.Abstractions.Security
{
    public static class Hash
    {
        // Upper-case hex (64 characters). Always hash with this method, both when storing and when looking up a value.
        // It is unsalted, so use it only for high-entropy secrets (invitation codes, refresh tokens), never for passwords.
        public static string ComputeSha256Hash(string rawData)
        {
            byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
            return Convert.ToHexString(hashBytes);
        }
    }
}
