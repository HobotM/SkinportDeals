using Deals.Worker.Services;
using Microsoft.AspNetCore.Mvc;
using SkinportBackend.Models;
using SkinportBackend.Services;

namespace SkinportBackend.Controllers;

[ApiController]
[Route("skinport")]
public sealed class SkinportController : ControllerBase
{
    private readonly RuleEngine _rules;
    private readonly IDealNotifier _notifier; // zamiast DealNotifier

    public SkinportController(RuleEngine rules, IDealNotifier notifier)
    {
        _rules = rules;
        _notifier = notifier;
    }

    [HttpPost]
    public async Task<IActionResult> Ingest([FromBody] SaleFeedDto payload)
    {
        if (payload == null || payload.Sales.Count == 0)
            return BadRequest(new { error = "Payload empty or invalid." });

        var deals = _rules.FilterDeals(payload).ToList();
        Console.WriteLine($"[INGEST] received={payload.Sales.Count} deals={deals.Count}");
        foreach (var (sale, pct) in deals)
            await _notifier.NotifyAsync(sale, pct);

        return Accepted(new { received = payload.Sales.Count, deals = deals.Count });
    }
}

