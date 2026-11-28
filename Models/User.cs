using System;

namespace SoleipharmaWin.Models
{
    public class User
    {
        public long Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Role { get; set; }
        public string? Branch { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public bool IsLocked { get; set; }
        public string Status { get; set; } = "active";
        public int FailedLoginAttempts { get; set; }
        public DateTime? CreatedAt { get; set; }

        public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : Username;
    }
}
