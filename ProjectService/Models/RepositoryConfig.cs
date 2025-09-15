namespace ReposService.Data
{
    public class RepositoryConfig
    {
        public int Id { get; set; }
        public int RepositoryId { get; set; }
        public string FilePath { get; set; } = "";
        public string Content { get; set; } = "";
        public string ConfigType { get; set; } = "";
    }
}
