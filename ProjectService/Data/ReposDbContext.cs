namespace ProjectService.Data;
using Microsoft.EntityFrameworkCore;
using ReposService.Data;
using ReposService.Models;

public class ReposDbContext : DbContext
{
    public ReposDbContext(DbContextOptions<ReposDbContext> options) : base(options) { }

    public DbSet<Repository> Repositories => Set<Repository>();
    public DbSet<RepositoryConfig> RepositoryConfigs => Set<RepositoryConfig>();
}