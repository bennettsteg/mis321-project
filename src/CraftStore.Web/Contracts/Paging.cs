namespace CraftStore.Web.Contracts;

/// <summary>
/// Search Results Page pagination math (ticket #17), shared by the query service and page model so the page used for
/// Skip/Take matches the pager.
/// </summary>
public static class Paging
{
    public const int PageSize = 24;

    /// <summary>Total pages for a result count; always at least 1.</summary>
    public static int TotalPages(int totalCount) =>
        totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)PageSize);

    /// <summary>
    /// Clamps a requested page into [1, TotalPages]. Non-positive (including the default from a non-numeric query
    /// value) becomes 1; past the end becomes the last page.
    /// </summary>
    public static int ClampPage(int requestedPage, int totalCount)
    {
        var totalPages = TotalPages(totalCount);
        if (requestedPage < 1) return 1;
        return requestedPage > totalPages ? totalPages : requestedPage;
    }
}
