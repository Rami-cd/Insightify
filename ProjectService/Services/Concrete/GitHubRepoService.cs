using ReposService.Models;
using ReposService.Services.Interface;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReposService.Services.Concrete
{
    public class GitHubRepoService : IGitHubRepoService
    {
        private readonly HttpClient _http;

        public GitHubRepoService(HttpClient http)
        {
            _http = http;
        }
        public async Task<List<Repository>> GetUserRepositories(string accessToken, string username, int userid)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"users/{username}/repos");
            request.Headers.UserAgent.ParseAdd("insightify");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            if (!string.IsNullOrEmpty(accessToken))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var response = await _http.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();

            var repos = JsonSerializer.Deserialize<List<GitHubRepoDto>>(json) ?? new();

            //Console.WriteLine("Fetched Repos II - Info Check: "+JsonSerializer.Serialize(repos, new JsonSerializerOptions { WriteIndented = true }));

            return repos.Select(r => new Repository
            {
                GitHubId = r.Id,
                UserId = userid,
                Name = r.Name ?? "unknown-repo",
                FullName = r.Full_Name ?? r.Name ?? "unknown-repo",
                HtmlUrl = r.Html_Url ?? string.Empty,
                Language = r.Language ?? "Unknown",
                UpdatedAt = r.Updated_At
            }).ToList();
        }
    }

    public record GitHubRepoDto(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("full_name")] string? Full_Name,
        [property: JsonPropertyName("html_url")] string? Html_Url,
        [property: JsonPropertyName("language")] string? Language,
        [property: JsonPropertyName("updated_at")] DateTime Updated_At
    );
}
