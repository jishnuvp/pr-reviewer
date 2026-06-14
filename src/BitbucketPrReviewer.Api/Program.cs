using System.Security.Claims;
using BitbucketPrReviewer.Api.Services;
using BitbucketPrReviewer.Api.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.Configure<BitbucketSettings>(builder.Configuration.GetSection("Bitbucket"));
builder.Services.Configure<GitHubSettings>(builder.Configuration.GetSection("GitHub"));
builder.Services.Configure<OpenAISettings>(builder.Configuration.GetSection("OpenAI"));
builder.Services.Configure<KeycloakSettings>(builder.Configuration.GetSection("Keycloak"));

var keycloakSettings = builder.Configuration.GetSection("Keycloak").Get<KeycloakSettings>()
    ?? throw new InvalidOperationException("Keycloak configuration is required.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = keycloakSettings.Authority;
        options.Audience = keycloakSettings.Audience;
        options.RequireHttpsMetadata = keycloakSettings.RequireHttpsMetadata;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = true,
            ValidAudiences = [keycloakSettings.Audience, "account"],
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddHttpClient();
builder.Services.AddHttpClient<BitbucketClient>((sp, client) =>
{
    var settings = sp.GetRequiredService<IOptions<BitbucketSettings>>().Value;
    if (!string.IsNullOrWhiteSpace(settings.BaseUrl))
    {
        client.BaseAddress = new Uri(settings.BaseUrl);
    }
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false
});

builder.Services.AddHttpClient<GitHubClient>((sp, client) =>
{
    var settings = sp.GetRequiredService<IOptions<GitHubSettings>>().Value;
    
    if (!string.IsNullOrWhiteSpace(settings.BaseUrl))
    {
        client.BaseAddress = new Uri(settings.BaseUrl);
    }
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    // Allow envs with corporate proxies/SSL interceptors if needed later
});

builder.Services.AddSingleton<PromptBuilder>();
builder.Services.AddSingleton<OpenAIClient>();
builder.Services.AddScoped<ReviewService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorWasm", policy =>
    {
        policy
            .WithOrigins("https://localhost:5244", "http://localhost:5243")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});


var app = builder.Build();
app.UseCors("BlazorWasm");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
