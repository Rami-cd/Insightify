namespace PreProdTestingService.DTO
{
    public class RepoMetadata
    {
        public string RepoUrl { get; set; } = "";
        public string LocalPath { get; set; } = "";
        public bool HasDockerfile { get; set; }
        public bool HasComposeFile { get; set; }
    }
}
