namespace SkinportBackend.Models;

public sealed class SaleDto
{
    public string? Name { get; set; }
        public string? MarketHashName { get; set; }
        public string? Phase { get; set; }
        public double? Float { get; set; }
        public PriceInfo? Price { get; set; }
        public PriceInfo? Median { get; set; }
        public string? Url { get; set; }

        // NEW:
        public string? Rarity { get; set; }     // np. "Covert"
        public string? Wear { get; set; }       // np. "Factory New" / "Minimal Wear"
        public string? NameColor { get; set; }  // np. "#eb4b4b" (czerwony)
}
