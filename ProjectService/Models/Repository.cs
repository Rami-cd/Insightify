namespace ReposService.Models;
public class Repository
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public long GitHubId { get; set; }
    public string Name { get; set; } = "";
    public string FullName { get; set; } = "";
    public string HtmlUrl { get; set; } = "";
    public string Language { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}