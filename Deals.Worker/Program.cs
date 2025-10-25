using Deals.Worker.Services;
using SkinportBackend.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SkinportOptions>(builder.Configuration.GetSection("SkinportOptions"));
builder.Services.Configure<DiscordOptions>(builder.Configuration.GetSection("Discord"));

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<RuleEngine>();
builder.Services.AddSingleton<IDealNotifier, DiscordWebhookNotifier>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", ts = DateTimeOffset.UtcNow }));
app.MapControllers();
var discordOpts = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<DiscordOptions>>().Value;
Console.WriteLine($"[BOOT] Discord webhook configured: {!string.IsNullOrWhiteSpace(discordOpts.WebhookUrl)}");


app.Run();

public sealed class SkinportOptions
{
    public string Currency { get; set; } = "GBP";
    public double MinDiscountPercent { get; set; } = 1.0;
    public double MaxPrice { get; set; } = 1000;
    public int AllowedAppId { get; set; } = 730;
    public List<string> AllowedRarities { get; set; } = new();
    public List<string> AllowedWears { get; set; } = new();
    public bool RequireFloat { get; set; } = false;
    public double MinFloat { get; set; } = 0.0;
    public double MaxFloat { get; set; } = 1.0;
}

public sealed class DiscordOptions
{
    public string? WebhookUrl { get; set; }
    public bool UseEmbeds { get; set; } = true;
    public int SuppressDuplicatesMinutes { get; set; } = 10;
}
