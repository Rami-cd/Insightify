using System.Net.Http.Headers;
using System.Net;
using System.Text.Json;
using LibGit2Sharp;
using PreProdTestingService.DTO;
using PreProdTestingService.Services.Interfaces;

namespace PreProdTestingService.Services.Concrete
{
    public class RepoManager
    {
        private readonly string _cloneBasePath;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;

        public RepoManager(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;

            // Use project root -> /repos
            var projectRoot = Path.Combine(AppContext.BaseDirectory, "..", "..");
            _cloneBasePath = Path.Combine(projectRoot, "repos");
            Directory.CreateDirectory(_cloneBasePath);
        }

        //public async Task<RepoMetadata> CloneAndDetectAsync(string userJWT, int userId, string branch = "main", int repoId)
        //{
        //    // 1️⃣ Fetch GitHub token from AuthService
        //    string gitHubToken;
        //    try
        //    {
        //        var authServiceUrl = _config["Services:AuthService"];
        //        var request = new HttpRequestMessage(HttpMethod.Get, $"{authServiceUrl}/{userId}");
        //        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userJWT);

        //        var response = await _httpClient.SendAsync(request);

        //        if (response.StatusCode == HttpStatusCode.Unauthorized)
        //            throw new UnauthorizedAccessException("Unable to retrieve user GitHub token");

        //        response.EnsureSuccessStatusCode();

        //        var content = await response.Content.ReadAsStringAsync();
        //        var tokenData = JsonSerializer.Deserialize<Dictionary<string, string>>(content);

        //        gitHubToken = tokenData?["realToken"] ?? throw new Exception("GitHub token missing in AuthService response");


        //        var reposServiceUrl = _config["Services:ReposService"];
        //        var request = new HttpRequestMessage(HttpMethod.Get, $"{reposServiceUrl}/repos/{repoId}");
        //        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userJWT);

        //        var response = await _httpClient.SendAsync(request);
        //        if (response.StatusCode == HttpStatusCode.Unauthorized)
        //            throw new UnauthorizedAccessException("Unable to retrieve user GitHub token");


        //        if (response.IsSuccessStatusCode)
        //        {
        //            var content = await response.Content.ReadAsStringAsync();
        //            var tokenData = JsonSerializer.Deserialize<Dictionary<string, string>>(content);
        //            return tokenData?["realToken"] ?? string.Empty;
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        throw new Exception("Failed to retrieve user token from AuthService", ex);
        //    }

        //    string repoName = Path.GetFileNameWithoutExtension(repoUrl);
        //    string repoPath = Path.Combine(_cloneBasePath, $"{repoName}_{Guid.NewGuid()}");

        //    Console.WriteLine($"Cloning {repoUrl} into {repoPath} ...");

        //    Repository.Clone(repoUrl, repoPath, new CloneOptions
        //    {
        //        BranchName = branch
        //    });

        //    string dockerfile = Path.Combine(repoPath, "Dockerfile");
        //    string composeFile = Path.Combine(repoPath, "docker-compose.yml");

        //    var metadata = new RepoMetadata
        //    {
        //        RepoUrl = repoUrl,
        //        LocalPath = repoPath,
        //        HasDockerfile = File.Exists(dockerfile),
        //        HasComposeFile = File.Exists(composeFile)
        //    };

        //    Console.WriteLine("Detection complete:");
        //    Console.WriteLine($"- Dockerfile: {(metadata.HasDockerfile ? "✅" : "❌")}");
        //    Console.WriteLine($"- docker-compose.yml: {(metadata.HasComposeFile ? "✅" : "❌")}");

        //    return metadata;
        //}
    }
}
