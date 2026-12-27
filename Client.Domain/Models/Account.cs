using System;

namespace Client.Domain.Models
{
    /// <summary>Authenticated user profile and session metadata (never stores secrets).</summary>
    public class Account
    {
        public string Id { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string Role { get; set; } = "Guest";

        public string SessionId { get; set; } = string.Empty;

        public DateTimeOffset? SessionExpiresUtc { get; set; }

        public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Username);
    }
}
