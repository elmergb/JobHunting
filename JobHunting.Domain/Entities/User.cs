using JobHunting.Domain.Primatives;
using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Domain.Entities
{
    public class User : AggregateRoot<UserId>
    {
        public string FirstName { get; private set; }
        public string? MiddleName { get; private set; }
        public string LastName { get; private set; }
        public string Email { get; private set; }

        public string PasswordHash { get; private set; }
        public bool IsActive { get; private set; }

        public DateTime CreatedAt { get; private set; }

        public UserProfile? Profile { get; private set; }

        private User() { } // EF Core

        public static User Create(
            string firstName,
            string? middleName,
            string lastName,
            string email,
            string passwordHash)
        {
            return new User
            {
                Id = UserId.New(),
                FirstName = firstName,
                MiddleName = middleName,
                LastName = lastName,
                Email = email,
                PasswordHash = passwordHash,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
        }

        public void SetPassword(string passwordHash)
        {
            PasswordHash = passwordHash;
        }

        public void ChangePassword(string newPassword)
        {
            PasswordHash = newPassword;
           
        }

        public void ChangeEmail(string newEmail)
        {
            Email = newEmail;
        }

        public void Deactivate() => IsActive = false;
        public void Activate()   => IsActive = true;
    }
}
