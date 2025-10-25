using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SkinportBackend.Models;

namespace SkinportBackend.Services;

public sealed class DiscordWebhookNotifier : IDealNotifier
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly DiscordOptions _opt;
    private static readonly ConcurrentDictionary<string, DateTimeOffset> _sent = new();

    public DiscordWebhookNotifier(IHttpClientFactory httpFactory, IOptions<DiscordOptions> opt)
    {
        _httpFactory = httpFactory;
        _opt = opt.Value;
    }

    public async Task NotifyAsync(SaleDto sale, double discountPct)
    {
        if (string.IsNullOrWhiteSpace(_opt.WebhookUrl))
        {
            Console.WriteLine($"[DEAL] {sale.Name} → {sale.Price?.Amount:0.00} ({discountPct:0.0}% below median) {sale.Url}");
            return;
        }

        var key = !string.IsNullOrWhiteSpace(sale.Url) ? sale.Url! : (sale.Name ?? "unknown");
        var now = DateTimeOffset.UtcNow;

        if (_sent.TryGetValue(key, out var last) &&
            now - last < TimeSpan.FromMinutes(_opt.SuppressDuplicatesMinutes))
        {
            return;
        }

        _sent[key] = now;

        var client = _httpFactory.CreateClient();

        var payload = _opt.UseEmbeds
            ? BuildEmbedPayload(sale, discountPct)
            : BuildTextPayload(sale, discountPct);

        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, _opt.WebhookUrl)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json")
            };

            using var resp = await client.SendAsync(req);
            if (resp.IsSuccessStatusCode) return;

            if (resp.StatusCode == (HttpStatusCode)429 || (int)resp.StatusCode >= 500)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt * attempt));
                continue;
            }

            var body = await resp.Content.ReadAsStringAsync();
            Console.Error.WriteLine($"[Discord] Error ({(int)resp.StatusCode}): {body}");
            return;
        }
    }

    private static object BuildTextPayload(SaleDto s, double discountPct)
    {
        var text =
$@"**LOWEST LISTING**: {s.Name}
Price: £{s.Price?.Amount:0.00}
Wear/Float: {(s.Wear ?? "Unknown")}{(s.Float is not null ? $" / {s.Float:0.0000}" : "")}
{(string.IsNullOrWhiteSpace(s.Url) ? "" : s.Url)}";
        return new { content = text };
    }
    private static object BuildEmbedPayload(SaleDto s, double discountPct)
    {
        var color = 0xEB4B4B; // np. Covert
        return new
        {
            embeds = new[] {
            new {
                title = s.Name ?? "CS2 Item",
                url = s.Url,
                color,
                fields = new[] {
                    new { name = "Price", value = $"£{s.Price?.Amount:0.00}", inline = true },
                    new { name = "Wear / Float", value = $"{(s.Wear ?? "Unknown")}{(s.Float is not null ? $" / {s.Float:0.0000}" : "")}", inline = true },
                    },
                timestamp = DateTimeOffset.UtcNow.ToString("o")
            }
        }
        };
    }
}
