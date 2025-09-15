using System.Text.Json.Serialization;

namespace AuthService.NewFolder
{
    public class GitHubUserDto
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("login")]
        public string Login { get; set; } = null!;

        [JsonPropertyName("avatar_url")]
        public string AvatarUrl { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string? Name { get; set; } = null!;
    }
}
