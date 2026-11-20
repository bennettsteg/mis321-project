using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Reporting (Manager only), one read endpoint per chart family. The page polls these about every 30 seconds while it
/// is visible; each call is a live aggregate over Orders and Products.
/// </summary>
[Route("api/admin/reports")]
[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]
public class AdminReportsController(IReportingService reports) : AdminApiController
{
    [HttpGet("kpis")]
    public Task<KpiReport> Kpis() => reports.GetKpisAsync();

    [HttpGet("inventory")]
    public Task<InventoryReport> Inventory() => reports.GetInventoryAsync();

    [HttpGet("sales")]
    public async Task<ActionResult<SalesReport>> Sales([FromQuery] int days = 30)
    {
        if (!ReportingService.AllowedDays.Contains(days))
        {
            ModelState.AddModelError(nameof(days), "Choose 7, 30 or 90 days.");
            return ValidationProblem(ModelState);
        }
        return await reports.GetSalesAsync(days);
    }
}
