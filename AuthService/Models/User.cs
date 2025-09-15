namespace AuthService.Models
{
    public class User
    {
        public int Id { get; set; }  // internal primary key

        // External provider information
        public string Provider { get; set; } = "github"; // for extensibility
        public long ProviderId { get; set; } // GitHub's "id" field

        // Basic identity info
        public string UserName { get; set; } = null!;
        public string DisplayName { get; set; } = string.Empty;
        public string AvatarUrl { get; set; } = string.Empty;

        // Tokens (stored carefully)
        public string EncryptedAccessToken { get; set; }
        public DateTime AccessTokenRetrievedAt { get; set; } = DateTime.UtcNow;

        // Audit info
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
