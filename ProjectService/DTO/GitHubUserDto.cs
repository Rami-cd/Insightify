namespace ProjectService.DTO
{
    using System.Text.Json.Serialization;
    public class GithubUserDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("userName")]
        public string UserName { get; set; }

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; }

        [JsonPropertyName("avatarUrl")]
        public string AvatarUrl { get; set; }

        [JsonPropertyName("providerId")]
        public long GithubId { get; set; }

        [JsonPropertyName("accessToken")]
        public string GithubToken { get; set; }
    }
}
