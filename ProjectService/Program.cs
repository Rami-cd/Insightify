using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProjectService.Data;
using ProjectService.Settings;
using ReposService.Models;
using ReposService.Services.Concrete;
using ReposService.Services.Interface;

// === Setup ===
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("AuthService", client =>
{
    client.BaseAddress = new Uri("https://localhost:5001"); // AuthService URL
});

builder.Services.AddDbContext<ReposDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddHttpClient<IGitHubRepoService, GitHubRepoService>(client =>
{
    client.BaseAddress = new Uri("https://api.github.com/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("insightify");
});

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("Jwt"));

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.Secret))
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                // Read token from cookie
                if (context.Request.Cookies.TryGetValue("auth_token", out var token))
                {
                    context.Token = token;
                }
                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                // Suppress the default WWW-Authenticate header
                context.HandleResponse();

                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";

                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    message = "Unauthorized"
                });
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";

                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    message = "Forbidden"
                });
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<IRepoConfigFetcher, RepoConfigFetcher>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// === Fetch and store repos for a user ===
app.MapPost("/repos/sync", [Authorize] async (
    IGitHubRepoService gitHubService,
    ReposDbContext db,
    HttpClient http,
    IConfiguration config,
    HttpContext ctx) =>
{

    // Extract userId from JWT claims
    var userIdClaim = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim))
        return Results.Unauthorized();

    var userId = int.Parse(userIdClaim);

    //Console.WriteLine("extracted user id: " + userId);

    // 1. Call Auth Service to get encrypted GitHub token
    // Get JWT from incoming request
    var authHeader = ctx.Request.Headers["Authorization"].ToString();

    if (string.IsNullOrEmpty(authHeader))
    {
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);
    }

    // Call Auth Service with Authorization header
    var authServiceUrl = config["Services:AuthService"];
    var request = new HttpRequestMessage(HttpMethod.Get, $"{authServiceUrl}/{userId}");
    request.Headers.Add("Authorization", authHeader);

    var fetchAuthInfo = await http.SendAsync(request);

    if (!fetchAuthInfo.IsSuccessStatusCode)
        return Results.Json(new
        {
            success = false,
            message = "Could not retrieve GitHub token from Auth Service"
        }, statusCode: StatusCodes.Status400BadRequest);

    var fetchAuthInfoDTO = await fetchAuthInfo.Content.ReadFromJsonAsync<AuthUserDto>();

    // 2. Fetch repos from GitHub API
    var repos = await gitHubService.GetUserRepositories(fetchAuthInfoDTO.realToken, fetchAuthInfoDTO.userName, userId);

    // 3. Save/update repos in DB
    foreach (var repo in repos)
    {
        //Console.WriteLine("Information about repo II: " + repo);
        var existing = await db.Repositories
            .FirstOrDefaultAsync(r => r.GitHubId == repo.GitHubId);

        if (existing is null)
        {
            db.Repositories.Add(repo);
        }
        else
        {
            existing.Name = repo.Name;
            existing.UserId = repo.UserId;
            existing.FullName = repo.FullName;
            existing.HtmlUrl = repo.HtmlUrl;
            existing.Language = repo.Language;
            existing.UpdatedAt = repo.UpdatedAt;
        }
    }
    await db.SaveChangesAsync();

    return Results.Json(new
    {
        success = true,
        message = "Synced repos"
    }, statusCode: StatusCodes.Status202Accepted);
})
.RequireAuthorization();

// === Get repos for a user from DB ===
app.MapGet("/repos", [Authorize] async (
    ReposDbContext db,
    HttpContext ctx) =>
{
    var userIdClaim = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim))
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);

    var userId = int.Parse(userIdClaim);
    var repos = await db.Repositories
        .Where(r => r.UserId == userId)
        .ToListAsync();

    return Results.Json(new
    {
        success = true,
        message = "Request successful",
        data = repos
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

// === Get repos for a user from DB with a specific id ===
app.MapGet("/repos/{repoId}", [Authorize] async (
    int repoId,
    ReposDbContext db,
    HttpContext ctx) =>
{
    var userIdClaim = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim))
    {
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var userId = int.Parse(userIdClaim);

    var repo = await db.Repositories
        .Where(r => r.UserId == userId && r.Id == repoId)
        .ToListAsync();

    return Results.Json(new
    {
        success = true,
        message = "Request successful",
        data = repo
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

// === Sync docker configs for a repo ===
app.MapPost("/repos/sync-configs/{repoId}", [Authorize] async (
    int repoId,
    ReposDbContext db,
    IRepoConfigFetcher fetcher,
    ClaimsPrincipal user,
    HttpContext ctx) =>
{
    //var userIdClaim = ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    //if (string.IsNullOrEmpty(userIdClaim))
    //    return Results.Unauthorized();

    //var userId = int.Parse(userIdClaim);

    var authHeader = ctx.Request.Headers["Authorization"].ToString();

    if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
    {
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var userJwt = authHeader.Substring("Bearer ".Length);

    // deleting previous configs
    var existingConfigs = await db.RepositoryConfigs
        .Where(c => c.RepositoryId == repoId)
        .ToListAsync();

    if (existingConfigs.Any())
    {
        db.RepositoryConfigs.RemoveRange(existingConfigs);
        await db.SaveChangesAsync();
    }

    var configs = await fetcher.ScanRepositoryAsync(repoId, userJwt);

    if (!configs.Any())
    {
        return Results.Json(new
        {
            success = false,
            message = "No Docker configuration files found"
        }, statusCode: StatusCodes.Status404NotFound);
    }

    return Results.Json(new
    {
        success = true,
        message = "Request successful",
        data = new
        {
            message = $"Found {configs.Count} Docker config files",
            configs = configs.Select(c => new { c.FilePath, c.ConfigType })
        }
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

// === Get repo config files ===
app.MapGet("/repos/configs/{repoId:int}", [Authorize] async (
    int repoId,
    ReposDbContext db,
    ClaimsPrincipal user) =>
{
    var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim))
    {
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var userId = int.Parse(userIdClaim);

    var repo = await db.Repositories
        .AsNoTracking()
        .FirstOrDefaultAsync(r => r.Id == repoId && r.UserId == userId);

    if (repo is null)
    {
        return Results.Json(new
        {
            success = false,
            message = $"Repository {repoId} not found for this user"
        }, statusCode: StatusCodes.Status404NotFound);
    }

    var configs = await db.RepositoryConfigs
        .AsNoTracking()
        .Where(c => c.RepositoryId == repo.Id)
        .ToListAsync();

    if (configs.Count == 0)
    {
        return Results.Json(new
        {
            success = false,
            message = $"No configs found for repository {repo.FullName}"
        }, statusCode: StatusCodes.Status404NotFound);
    }

    return Results.Json(new
    {
        success = true,
        message = "Request successful",
        data = new
        {
            success = true,
            repository = new
            {
                repo.Id,
                repo.Name,
                repo.FullName,
                repo.HtmlUrl,
                repo.Language,
                repo.UpdatedAt
            },
            configs = configs.Select(c => new
            {
                c.Id,
                c.FilePath,
                c.ConfigType,
                c.Content
            })
        }
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

app.Run();

// === DTOs & Models ===
record AuthUserDto(string realToken, string userName);
