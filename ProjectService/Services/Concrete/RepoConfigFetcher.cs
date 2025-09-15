using System.Text.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ProjectService.Data;
using ReposService.Data;
using ReposService.Models;
using ReposService.Services.Interface;
using System.Net.Http.Headers;
using System.Net;

namespace ReposService.Services.Concrete
{
    public class RepoConfigFetcher : IRepoConfigFetcher
    {
        private readonly HttpClient _httpClient;
        private readonly ReposDbContext _context;
        private readonly IConfiguration _config;

        public RepoConfigFetcher(HttpClient httpClient, ReposDbContext context, IConfiguration config)
        {
            _httpClient = httpClient;
            _context = context;
            _config = config;
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "ReposService");
        }

        public async Task<List<RepositoryConfig>> ScanRepositoryAsync(int repositoryId, string userJWT)
        {
            var repo = await _context.Repositories.FindAsync(repositoryId);
            if (repo == null) return new List<RepositoryConfig>();

            // Get user's GitHub token from AuthService
            var userToken = await GetUserTokenAsync(repo.UserId, userJWT);
            Console.WriteLine("user unprotected token: " + userToken);

            if (string.IsNullOrEmpty(userToken))
                throw new UnauthorizedAccessException("Unable to retrieve user GitHub token");

            var parts = repo.FullName.Split('/');
            var owner = parts[0];
            var repoName = parts[1];

            var savedConfigs = new List<RepositoryConfig>();
            var filesToCheck = new[] { "Dockerfile", "docker-compose.yml", "docker-compose.yaml" };

            foreach (var fileName in filesToCheck)
            {
                var content = await GetFileContent(owner, repoName, fileName, userToken);
                if (!string.IsNullOrEmpty(content))
                {
                    var config = new RepositoryConfig
                    {
                        RepositoryId = repositoryId,
                        FilePath = fileName,
                        Content = content,
                        ConfigType = fileName.Contains("compose") ? "DockerCompose" : "Dockerfile"
                    };

                    _context.RepositoryConfigs.Add(config);
                    savedConfigs.Add(config);
                }
            }

            await _context.SaveChangesAsync();
            return savedConfigs;
        }
        public async Task<string> GetUserTokenAsync(int userId, string userJWT)
        {
            try
            {
                var authServiceUrl = _config["Services:AuthService"];
                var request = new HttpRequestMessage(HttpMethod.Get, $"{authServiceUrl}/{userId}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userJWT);

                var response = await _httpClient.SendAsync(request);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    throw new UnauthorizedAccessException("Unable to retrieve user GitHub token");


                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var tokenData = JsonSerializer.Deserialize<Dictionary<string, string>>(content);
                    return tokenData?["realToken"] ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to retrieve user token from AuthService", ex);
            }

            return string.Empty;
        }
        public async Task<string> GetFileContent(string owner, string repo, string fileName, string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{owner}/{repo}/contents/{fileName}");
                request.Headers.Add("Authorization", $"Bearer {token}");
                request.Headers.Add("User-Agent", "ReposService");

                var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode) return string.Empty;

                var content = await response.Content.ReadAsStringAsync();
                var json = JsonDocument.Parse(content);

                if (json.RootElement.TryGetProperty("content", out var contentElement))
                {
                    var base64Content = contentElement.GetString();
                    return Encoding.UTF8.GetString(Convert.FromBase64String(base64Content));
                }
            }
            catch
            {
                // File doesn't exist
            }

            return string.Empty;
        }
    }
}
