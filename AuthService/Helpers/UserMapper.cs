using AuthService.Models;
using AuthService.NewFolder;

namespace AuthService.Helpers
{
    public static class UserMapper
    {
        public static User ToUserEntity(GitHubUserDto dto, string accessToken)
        {
            return new User
            {
                Provider = "github",
                ProviderId = dto.Id,
                UserName = dto.Login,
                DisplayName = dto.Name ?? dto.Login,
                AvatarUrl = dto.AvatarUrl,
                EncryptedAccessToken = accessToken,
                AccessTokenRetrievedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
        }
    }

}
