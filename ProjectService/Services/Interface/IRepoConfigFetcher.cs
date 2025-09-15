using ReposService.Data;
using ReposService.Models;

namespace ReposService.Services.Interface
{
    public interface IRepoConfigFetcher
    {
        Task<List<RepositoryConfig>> ScanRepositoryAsync(int repositoryId, string userJWT);
        Task<string> GetUserTokenAsync(int userId, string userJWT);
        Task<string> GetFileContent(string owner, string repo, string fileName, string token);
    }
}
