
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SmartInventory.Seeds")]
namespace SmartInventory.Domain.Identity
{
    public class User
    {
        public Guid Id { get; private set; } = Guid.NewGuid();

        public string Email { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        private User()
        {
        }

        internal static User CreateActive(Guid id, string name, string username, string email, string passwordHash) 
        {
            if (id == Guid.Empty)
            {
                throw new ArgumentException("A user id is required.", nameof(id));
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A name is required.", nameof(name));
            }
            if (string.IsNullOrWhiteSpace(username))
            {
                throw new ArgumentException("A username is required.", nameof(username));
            }
            if (string.IsNullOrWhiteSpace(email))
            {
                throw new ArgumentException("An email is required.", nameof(email));
            }
            if (string.IsNullOrWhiteSpace(passwordHash))
            {
                throw new ArgumentException("A password hash is required.", nameof(passwordHash));
            }

            return new User
            {
                Id = id,
                Name = name,
                Username = username,
                Email = email,
                PasswordHash = passwordHash,
                IsActive = true
            };
        }

        public static User CreateActive(string name, string username, string email, string passwordHash)
        {
            return CreateActive(Guid.NewGuid(), name, username, email, passwordHash);
        }
    }
}
