using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Models;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Reporting;
using CraftStore.Web.Services.Reporting.Export;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Reporting (Manager only), one read endpoint per chart family. The page polls these about every 30 seconds while it
/// is visible; each call is a live aggregate over Orders and Products.
///
/// Sales take either a preset <c>days</c> (7, 30 or 90, ending today) or a custom <c>from</c>/<c>to</c> range of store
/// dates (up to <see cref="ReportingService.MaxRangeDays"/> days, ending no later than today), plus an optional
/// <c>channel</c> (Online or InStore) and <c>categoryId</c>. Inventory takes an optional <c>categoryId</c>, and so does
/// its export.
/// </summary>
[Route("api/admin/reports")]
[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]
public class AdminReportsController(IReportingService reports, IInventoryExportService exports, StoreCalendar calendar) : AdminApiController
{
    [HttpGet("kpis")]
    public Task<KpiReport> Kpis() => reports.GetKpisAsync();

    [HttpGet("filters")]
    public Task<ReportFilterOptions> Filters() => reports.GetFilterOptionsAsync();

    [HttpGet("inventory")]
    public async Task<ActionResult<InventoryReport>> Inventory([FromQuery] int? categoryId = null)
    {
        if (categoryId is <= 0)
        {
            ModelState.AddModelError(nameof(categoryId), "Choose a Category.");
            return ValidationProblem(ModelState);
        }
        return await reports.GetInventoryAsync(categoryId);
    }

    [HttpGet("inventory/export")]
    public async Task<IActionResult> ExportInventory([FromQuery] string? format = "xlsx", [FromQuery] int? categoryId = null)
    {
        if (!Enum.TryParse<ReportFormat>(format, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed) || int.TryParse(format, out _))
            ModelState.AddModelError(nameof(format), "Choose csv, xlsx or pdf.");
        if (categoryId is <= 0)
            ModelState.AddModelError(nameof(categoryId), "Choose a Category.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var file = await exports.ExportAsync(parsed, categoryId);
        if (file is null) return NotFound(new { message = "That Category no longer exists." });

        // Reports change with every sale: never serve a cached copy.
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("sales")]
    public async Task<ActionResult<SalesReport>> Sales(
        [FromQuery] int? days = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] string? channel = null,
        [FromQuery] int? categoryId = null)
    {
        var filter = ResolveSalesFilter(days, from, to, channel, categoryId);
        if (filter is null) return ValidationProblem(ModelState);
        return await reports.GetSalesAsync(filter);
    }

    /// <summary>The filter the query asks for, or null with the problems in ModelState.</summary>
    private SalesFilter? ResolveSalesFilter(int? days, DateOnly? from, DateOnly? to, string? channel, int? categoryId)
    {
        var today = calendar.Today;
        DateOnly start = default, end = default;

        if (from is not null || to is not null)
        {
            if (days is not null)
                ModelState.AddModelError(nameof(days), "Give either days or a from/to range, not both.");
            if (from is null || to is null)
            {
                ModelState.AddModelError(from is null ? nameof(from) : nameof(to), "A custom range needs both a start and an end date.");
            }
            else
            {
                (start, end) = (from.Value, to.Value);
                if (end < start)
                    ModelState.AddModelError(nameof(to), "The end date must be on or after the start date.");
                else if (end > today)
                    ModelState.AddModelError(nameof(to), "The end date can't be in the future.");
                else if (end.DayNumber - start.DayNumber + 1 > ReportingService.MaxRangeDays)
                    ModelState.AddModelError(nameof(from), $"Choose a range of at most {ReportingService.MaxRangeDays} days.");
            }
        }
        else
        {
            var preset = days ?? 30;
            if (!ReportingService.AllowedDays.Contains(preset))
                ModelState.AddModelError(nameof(days), "Choose 7, 30 or 90 days.");
            (start, end) = (today.AddDays(-(preset - 1)), today);
        }

        string? channelName = null;
        if (!string.IsNullOrWhiteSpace(channel) && !channel.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<OrderChannel>(channel, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(channel, out _))
                channelName = parsed.ToString();
            else
                ModelState.AddModelError(nameof(channel), "Choose Online or InStore.");
        }

        if (categoryId is <= 0)
            ModelState.AddModelError(nameof(categoryId), "Choose a Category.");

        return ModelState.IsValid ? new SalesFilter(start, end, channelName, categoryId) : null;
    }
}
