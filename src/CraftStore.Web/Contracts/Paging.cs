namespace CraftStore.Web.Contracts;

/// <summary>
/// Shared pagination math for the Search Results Page (ticket #17), used by both the query-building service and
/// the page model so the "effective" page number used to compute Skip/Take always matches the one shown as the
/// pager's current page.
/// </summary>
public static class Paging
{
    public const int PageSize = 24;

    /// <summary>Total number of pages for a given result count. Always at least 1, even when there are 0 results.</summary>
    public static int TotalPages(int totalCount) =>
        totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)PageSize);

    /// <summary>
    /// Clamps a requested page number into [1, TotalPages]. A non-positive request (including the model-binding
    /// default left behind by a non-numeric query value) clamps up to 1; a request past the end clamps down to the
    /// last page instead of erroring.
    /// </summary>
    public static int ClampPage(int requestedPage, int totalCount)
    {
        var totalPages = TotalPages(totalCount);
        if (requestedPage < 1) return 1;
        return requestedPage > totalPages ? totalPages : requestedPage;
    }
}
