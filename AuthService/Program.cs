// Required using directives for EF Core, authentication, web utilities, and crypto
using AuthService.Data;
using AuthService.DTO;
using AuthService.Helpers;
using AuthService.Models;
using AuthService.NewFolder;
using AuthService.Services.Concrete;
using AuthService.Services.Interface;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

// Create builder for configuring services and middleware
var builder = WebApplication.CreateBuilder(args);

// === Dependency Injection Configuration ===

// Register the database context and configure it to use SQL Server
builder.Services.AddDbContext<AuthDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// cash for per session temp data
builder.Services.AddMemoryCache();

// Enable CORS to allow the frontend (usually running at localhost:5173) to interact with the API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("https://localhost:5173")
              .AllowCredentials() // Allow cookies or credentials across origins
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("Jwt"));

builder.Services.AddScoped<IJwtService, JwtService>();

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();
var jwtExpiryMinutes = jwtSettings.ExpiryMinutes;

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

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("https://localhost:5173")
              .AllowCredentials()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddDataProtection();

builder.Services.AddScoped<ITokenProtectionService, TokenProtectionService>();

var app = builder.Build();

app.UseHttpsRedirection();           // Redirect HTTP requests to HTTPS
app.UseCors("AllowFrontend");        // Apply the frontend CORS policy
app.UseAuthentication();
app.UseAuthorization();

// === GitHub OAuth Configuration ===

var githubConfig = builder.Configuration.GetSection("Authentication:GitHub");
var githubClientId = githubConfig["ClientId"];
var githubRedirectUri = githubConfig["RedirectUri"];
var githubClientSecret = githubConfig["ClientSecret"];

// === OAuth Entry Point ===
// This endpoint generates the GitHub authorization URL with PKCE parameters
app.MapGet("/login/github", (
    HttpContext context,
    IMemoryCache cache) =>
{
    string state = RandomCodes.GenerateRandomString(32);         // CSRF protection
    string codeVerifier = RandomCodes.GenerateRandomString(64);  // PKCE verifier
    string codeChallenge = RandomCodes.GenerateCodeChallenge(codeVerifier); // PKCE challenge

    // Store verifier with automatic expiration
    cache.Set(state, codeVerifier, TimeSpan.FromMinutes(5));

    var queryParams = new Dictionary<string, string?>
    {
        ["client_id"] = githubClientId,
        ["redirect_uri"] = githubRedirectUri,
        ["scope"] = "repo user",
        ["state"] = state,
        ["code_challenge"] = codeChallenge,
        ["code_challenge_method"] = "S256"
    };

    var githubAuthUrl = QueryHelpers.AddQueryString(
        "https://github.com/login/oauth/authorize", queryParams);

    return Results.Redirect(githubAuthUrl); // Redirect user to GitHub's OAuth flow
})
.RequireAuthorization();

// === OAuth Callback Endpoint ===
// GitHub redirects here after user authorizes the app
app.MapGet("/github/callback", async (
    HttpContext context,
    AuthDbContext db,
    IMemoryCache cache,
    IJwtService jwtService,
    ILogger<Program> logger,
    ITokenProtectionService tokenProtector) =>
{
    var query = context.Request.Query;
    string? code = query["code"];
    string? returnedState = query["state"];

    // Validate state and ensure we have a code
    if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(returnedState))
        return Results.BadRequest("Missing code or state");

    if (!cache.TryGetValue(returnedState, out string? codeVerifier))
        return Results.BadRequest("Invalid or expired state");

    // memoryStore.Remove(returnedState); // Prevent reuse of this state (important for security)

    // Prepare request to GitHub for an access token
    var tokenRequest = new Dictionary<string, string>
    {
        ["client_id"] = githubClientId,
        ["client_secret"] = githubClientSecret,
        ["code"] = code,
        ["redirect_uri"] = githubRedirectUri,
        ["code_verifier"] = codeVerifier
    };

    using var httpClient = new HttpClient();
    var requestMessage = new HttpRequestMessage(HttpMethod.Post, "https://github.com/login/oauth/access_token")
    {
        Content = new FormUrlEncodedContent(tokenRequest)
    };
    requestMessage.Headers.Add("Accept", "application/json");

    var tokenResponse = await httpClient.SendAsync(requestMessage);
    if (!tokenResponse.IsSuccessStatusCode)
    {
        var errorText = await tokenResponse.Content.ReadAsStringAsync();
        return Results.BadRequest($"Token exchange failed: {errorText}");
    }

    var tokenContent = await tokenResponse.Content.ReadFromJsonAsync<GitHubTokenResponse>();

    // Sanity check: make sure access token was returned
    if (tokenContent?.AccessToken is null)
        return Results.BadRequest("No access token returned");

    // Fetch user details from GitHub using access token
    var userRequest = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
    userRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenContent.AccessToken);
    userRequest.Headers.UserAgent.ParseAdd("insightify"); // GitHub API requires a user-agent

    var userResponse = await httpClient.SendAsync(userRequest);
    if (!userResponse.IsSuccessStatusCode)
        return Results.BadRequest("Failed to fetch GitHub user info");

    var userJson = await userResponse.Content.ReadAsStringAsync();
    var dto = JsonSerializer.Deserialize<GitHubUserDto>(userJson);

    if (dto is null)
        return Results.BadRequest("Invalid GitHub user response");

    // Check if user exists in DB, else create
    var existingUser = await db.Users
        .FirstOrDefaultAsync(u => u.Provider == "github" && u.ProviderId == dto.Id);

    var encryptedToken = tokenProtector.Protect(tokenContent.AccessToken);

    if (existingUser is null)
    {
        var newUser = UserMapper.ToUserEntity(dto, encryptedToken);
        db.Users.Add(newUser);
    }
    else
    {
        existingUser.EncryptedAccessToken = encryptedToken;
        existingUser.UserName = dto.Login;
        existingUser.DisplayName = dto.Name ?? dto.Login;
        existingUser.AvatarUrl = dto.AvatarUrl;
        existingUser.UpdatedAt = DateTime.UtcNow;
    }

    await db.SaveChangesAsync();

    var user = existingUser ?? db.Users.First(u => u.ProviderId == dto.Id); // grab user from DB

    var jwt = jwtService.GenerateToken(user);

    logger.LogInformation("JWT issued for user {UserId}", user.Id);

    context.Response.Cookies.Append("auth_token", jwt, new CookieOptions
    {
        HttpOnly = true,         // prevents JS access
        Secure = true,           // HTTPS only
        SameSite = SameSiteMode.Strict, // or Strict/Lax depending on the setup
        Expires = DateTimeOffset.UtcNow.AddMinutes(jwtExpiryMinutes)
    });

    return Results.Redirect("https://localhost:5173/dashboard");

    //return Results.Json(new
    //{
    //    success = true,
    //    message = "Login successful",
    //    user = new
    //    {
    //        id = user.Id,
    //        userName = user.UserName,
    //        displayName = user.DisplayName,
    //        avatarUrl = user.AvatarUrl,
    //        githubId = user.ProviderId
    //    }
    //});
})
.RequireAuthorization();

// === Testing endpoint ===
app.MapGet("/api/me", [Authorize] (
    HttpContext context) =>
{
    var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if(userId.IsNullOrEmpty())
    {
        return Results.Json(new
        {
            success = false,
            message = "Unauthorized"
        }, statusCode: StatusCodes.Status401Unauthorized);
    }
    var userName = context.User.Identity?.Name ?? "unknown";

    var dto = new UserLoginResponse
    {
        userId = userId,
        userName = userName
    };

    return Results.Json(new
    {
        success = true,
        message = "You are authorized",
        data = dto
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

// === Logging user out ===
app.MapPost("/logout", [Authorize] (
    HttpContext context) =>
{
    context.Response.Cookies.Delete("auth_token");

    return Results.Redirect("https://localhost:5173/");
    //return Results.Ok(new { message = "Logged out successfully" });
})
.RequireAuthorization();

// === Get user by id ===
app.MapGet("/users/{id:int}", [Authorize] async (
    int id,
    AuthDbContext db,
    ITokenProtectionService tokenProtector) =>
{
    var u = await db.Users.FindAsync(id);
    if (u is null) return Results.Json(new
    {
        success = false,
        message = "User not found"
    }, statusCode: StatusCodes.Status404NotFound);

    return Results.Json(new
    {
        success = true,
        message = "User found",
        data = new
        {
            u.Id,
            u.UserName,
            u.DisplayName,
            u.Provider,
            u.ProviderId,
        }
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

// === Delete user ===
app.MapDelete("/users/{id:int}", [Authorize] async (
    int id,
    AuthDbContext db) =>
{
    var u = await db.Users.FindAsync(id);
    if (u is null) return Results.Json(new
    {
        success = false,
        message = "User not found"
    }, statusCode: StatusCodes.Status404NotFound);

    db.Users.Remove(u);
    await db.SaveChangesAsync();

    return Results.Json(new
    {
        success = true,
        message = "User Deleted"
    }, statusCode: StatusCodes.Status202Accepted);
})
.RequireAuthorization();

// === Get user token for auth service ===
app.MapGet("/authService/getToken/{id:int}", [Authorize] async (
    int id,
    AuthDbContext db,
    ITokenProtectionService tokenProtector) =>
{
    var user = await db.Users.FindAsync(id);

    if (user is null)
    {
        return Results.Json(new
        {
            success = false,
            message = "User not found"
        }, statusCode: StatusCodes.Status404NotFound);
    }

    return Results.Json(new
    {
        success = true,
        message = "Request successful",
        data = new Dictionary<string, string>
        {
            { "realToken", tokenProtector.Unprotect(user.EncryptedAccessToken) },
            { "userName", user.UserName }
        }
    }, statusCode: StatusCodes.Status200OK);
})
.RequireAuthorization();

app.Run();

// Maps GitHub's token response JSON
record GitHubTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("token_type")] string TokenType
);