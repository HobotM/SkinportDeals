using SkinportBackend.Models;

public sealed class SaleFeedDto
{
    public string? Currency { get; set; }
    public int? AppId { get; set; }
    public List<SaleDto> Sales { get; set; } = new();
}