using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SkinportBackend.Models; // dopasuj namespace modeli

namespace Deals.Worker.Services
{
    public sealed class RuleEngine
    {
        private readonly SkinportOptions _opt;

        private static readonly Regex WearFromNameRegex =
            new(@"\((Factory New|Minimal Wear|Field-Tested|Well-Worn|Battle-Scarred)\)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public RuleEngine(IOptions<SkinportOptions> opt) => _opt = opt.Value;

 public IEnumerable<(SaleDto sale, double discountPct)> FilterDeals(SaleFeedDto feed)
{
    if (feed.AppId is not null && feed.AppId != _opt.AllowedAppId)
        yield break;

    // Wstępna walidacja + wyprowadzenie wear/currency/rarity – bez mediany:
    var cleaned = new List<SaleDto>();
    foreach (var s in feed.Sales)
    {
        if (s.Price is null || s.Price.Amount <= 0)
        {
            DebugReject(s.Price is null ? "Price null" : "Price <= 0", s, feed);
            continue;
        }

        var currency = feed.Currency ?? s.Price.Currency ?? _opt.Currency;
        if (!string.Equals(currency, _opt.Currency, StringComparison.OrdinalIgnoreCase))
        {
            DebugReject($"Currency mismatch (got {currency})", s, feed);
            continue;
        }

        // Wear z pola lub z nazwy (tak jak dotąd)
        var wear = s.Wear;
        if (string.IsNullOrWhiteSpace(wear))
        {
            var name = s.Name ?? s.MarketHashName ?? string.Empty;
            var m = WearFromNameRegex.Match(name);
            if (m.Success) wear = NormalizeWear(m.Groups[1].Value);
        }
        s.Wear = wear;

        // Filtr wear (jeśli skonfigurowany)
        if (_opt.AllowedWears?.Count > 0)
        {
            if (string.IsNullOrWhiteSpace(wear) ||
                !_opt.AllowedWears.Any(w => string.Equals(w, wear, StringComparison.OrdinalIgnoreCase)))
            {
                DebugReject(string.IsNullOrWhiteSpace(wear) ? "Missing wear info" : $"Wear not allowed ({wear})", s, feed);
                continue;
            }
        }

        // Rarity (jak dotąd)
        if (_opt.AllowedRarities?.Count > 0)
        {
            var rarityOk = false;
            if (!string.IsNullOrWhiteSpace(s.Rarity))
            {
                rarityOk = _opt.AllowedRarities.Any(r =>
                    string.Equals(r, s.Rarity, StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.IsNullOrWhiteSpace(s.NameColor))
            {
                var isRed = s.NameColor.Equals("#eb4b4b", StringComparison.OrdinalIgnoreCase);
                rarityOk = isRed && _opt.AllowedRarities.Contains("Covert", StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                rarityOk = true;
            }

            if (!rarityOk)
            {
                DebugReject($"Rarity not allowed/unknown ({s.Rarity ?? s.NameColor ?? "none"})", s, feed);
                continue;
            }
        }

        // Limit ceny (w jednostkach waluty, jak dotąd)
        if (s.Price.Amount > _opt.MaxPrice)
        {
            DebugReject($"Price > MaxPrice ({s.Price.Amount:0.00} > {_opt.MaxPrice:0.00})", s, feed);
            continue;
        }

        // (Opcjonalnie) zakres float – bez zmian:
        if (_opt.RequireFloat)
        {
            if (s.Float is null)
            {
                DebugReject("Float required but missing", s, feed);
                continue;
            }
            var (minF, maxF) = GetFloatRangeForWear(s.Wear);
            if (s.Float < minF || s.Float > maxF)
            {
                DebugReject($"Float {s.Float:0.0000} out of {minF:0.00}-{maxF:0.00} for wear '{s.Wear ?? "?"}'", s, feed);
                continue;
            }
        }
        else if (s.Float is not null && (s.Float < _opt.MinFloat || s.Float > _opt.MaxFloat))
        {
            DebugReject($"Float {s.Float:0.0000} out of {_opt.MinFloat:0.00}-{_opt.MaxFloat:0.00}", s, feed);
            continue;
        }

        cleaned.Add(s);
    }

    // ✅ Klucz: grupowanie po (item, wear) i wybór najtańszego
    var groups = cleaned
    .GroupBy(s => (
        Name: (s.Name ?? s.MarketHashName ?? "unknown").Trim().ToUpperInvariant(),
        Wear: (s.Wear ?? "").Trim().ToUpperInvariant()
    ));

var bestPerWear = groups
    .Select(g => g.OrderBy(x => x.Price!.Amount).First())
    .OrderBy(x => x.Price!.Amount)
    .ToList();

foreach (var best in bestPerWear)
{
    yield return (best, 0.0); // bez median/discount
}

}

        private void DebugReject(string reason, SaleDto s, SaleFeedDto feed)
        {
            try
            {
                var name = s.Name ?? s.MarketHashName ?? "unknown";
                var price = s.Price?.Amount.ToString("0.00") ?? "null";
                var median = s.Median?.Amount.ToString("0.00") ?? "null";
                var wear = s.Wear ?? "null";
                var rarity = s.Rarity ?? "null";
                var cur = feed.Currency ?? s.Price?.Currency ?? "null";
                Console.WriteLine($"[FILTER-REJECT] {reason} | name='{name}' price={price} median={median} wear={wear} rarity={rarity} cur={cur}");
            }
            catch { /* no-op */ }
        }

        private static string NormalizeWear(string wear) => wear.Trim() switch
        {
            "Factory New" => "Factory New",
            "Minimal Wear" => "Minimal Wear",
            "Field-Tested" => "Field-Tested",
            "Well-Worn" => "Well-Worn",
            "Battle-Scarred" => "Battle-Scarred",
            _ => wear.Trim()
        };

        private static (double min, double max) GetFloatRangeForWear(string? wear) =>
            (wear ?? "").ToLowerInvariant() switch
            {
                "factory new"    => (0.00, 0.07),
                "minimal wear"   => (0.07, 0.15),
                "field-tested"   => (0.15, 0.38),
                "well-worn"      => (0.38, 0.45),
                "battle-scarred" => (0.45, 1.00),
                _                => (0.00, 1.00)
            };
    }
}
