using SkinportBackend.Models;

namespace SkinportBackend.Services;

public interface IDealNotifier
{
    Task NotifyAsync(SaleDto sale, double discountPct);
}
