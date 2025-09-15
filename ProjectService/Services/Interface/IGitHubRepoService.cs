using ReposService.Models;

namespace ReposService.Services.Interface
{
    public interface IGitHubRepoService
    {
        Task<List<Repository>> GetUserRepositories(string accessToken, string username, int userid);
    }
}
