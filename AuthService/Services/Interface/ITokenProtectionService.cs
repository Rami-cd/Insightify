namespace AuthService.Services.Interface
{
    public interface ITokenProtectionService
    {
        string Protect(string token);
        string Unprotect(string protectedToken);
    }
}
