using AuthService.Models;

namespace AuthService.Services.Interface
{
    public interface IJwtService
    {
        string GenerateToken(User user);
    }

}
