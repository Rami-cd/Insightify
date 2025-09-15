using AuthService.Services.Interface;
using Microsoft.AspNetCore.DataProtection;

namespace AuthService.Services.Concrete
{
    public class TokenProtectionService : ITokenProtectionService
    {
        private readonly IDataProtector _protector;

        public TokenProtectionService(IDataProtectionProvider provider)
        {
            _protector = provider.CreateProtector("Insightify.GitHubToken.v1");
        }

        public string Protect(string token) => _protector.Protect(token);

        public string Unprotect(string protectedToken) => _protector.Unprotect(protectedToken);
    }
}
