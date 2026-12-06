using FluentValidation;
using ForeverSky.Api;
using ForeverSky.Api.Assistant;
using ForeverSky.Api.Security;
using ForeverSky.Api.Users;
using ForeverSky.Api.Validation;
using ForeverSky.Data;
using ForeverSky.Data.Seed;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

ForeverSky.Api.DotEnv.Load(Directory.GetCurrentDirectory());
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddInMemoryCollection(ForeverSky.Api.LiveAddress.Defaults(builder.Configuration));

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is missing.");

builder.Services.AddData(connectionString);
builder.Services.AddDataProtection().PersistKeysToDbContext<AppDbContext>().SetApplicationName("ForeverSky");
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddAppSecurity(builder.Configuration, builder.Environment);
builder.Services.AddOptions<SeedOptions>().Bind(builder.Configuration.GetSection(SeedOptions.SectionName))
    .Validate(o => !o.TestUsers || o.TestUserPassword.Length >= 12, "Seed:TestUserPassword must be at least 12 characters.")
    .ValidateOnStart();
builder.Services.AddScoped<IdentitySeeder>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<UserAdminService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ForeverSky.Api.Audit.AuditLog>();
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.SectionName));
builder.Services.AddSingleton<IChatModel, AnthropicChatModel>();
builder.Services.AddScoped<AssistantService>();
builder.Services.Configure<ForeverSky.Api.Social.BufferOptions>(builder.Configuration.GetSection(ForeverSky.Api.Social.BufferOptions.SectionName));
builder.Services.AddHttpClient<ForeverSky.Api.Social.Buffer>(c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddScoped<ForeverSky.Api.Social.StudioFacts>();
builder.Services.AddScoped<ForeverSky.Api.Social.SocialWriter>();
builder.Services.AddScoped<ForeverSky.Api.Social.SocialPublisher>();
builder.Services.AddHostedService<ForeverSky.Api.Social.SocialTimer>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddControllers(o => o.Filters.Add<ValidationFilter>());
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}
else
{
    app.UseHsts();
}

app.UseAppSecurity();
app.MapControllers();
app.MapFallbackToFile(WebPages.Route, WebPages.Page, WebPages.Files).AllowAnonymous();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DatabaseHardening.ApplyAsync(db);
    await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
    if (app.Configuration["Seed:OwnerEmail"] is { Length: > 0 } ownerEmail
        && await scope.ServiceProvider.GetRequiredService<UserAdminService>().EnsureOwnerAsync(ownerEmail) is { } setupLink)
    {
        app.Logger.LogWarning("Owner account {Email} has no password yet. Set it within 24 hours with this one-time link: {Link}", ownerEmail, setupLink);
    }
}

app.Run();

public partial class Program;
