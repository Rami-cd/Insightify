using PreProdTestingService.DTO;

namespace PreProdTestingService.Services.Interfaces
{
    public interface IRepoManager
    {
        public Task<RepoMetadata> CloneAndDetectAsync(string userJWT, int userId, string branch, int repoId);
    }
}
