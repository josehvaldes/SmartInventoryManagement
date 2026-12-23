using System;
using System.Collections.Generic;
using System.Text;

namespace SmartInventory.Domain.Identity
{
    public class User
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Email { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        private User()
        {
        }

        public static User CreateActive(string name, string username, string email, string passwordHash, Guid tenantId)
        {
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
            if (tenantId == Guid.Empty)
            {
                throw new ArgumentException("A tenant id is required.", nameof(tenantId));
            }
            return new User
            {
                Id = Guid.NewGuid(),
                Name = name,
                Username = username,
                Email = email,
                PasswordHash = passwordHash,
                IsActive = true
            };
        }
    }
}
