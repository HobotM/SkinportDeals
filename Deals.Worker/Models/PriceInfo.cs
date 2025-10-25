namespace SkinportBackend.Models;

public sealed class PriceInfo
{
    public string? Currency { get; set; }
    public double Amount { get; set; }     // Store as double; ensure culture-invariant parsing on proxy side
}
