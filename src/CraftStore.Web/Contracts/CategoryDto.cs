namespace CraftStore.Web.Contracts;

public record CategoryDto(
    int Id,
    string Name,
    /// <summary>
    /// Primary Image (see GLOSSARY.md) URL of this Category's lowest-Id Product, used as the Landing Page "Shop by
    /// category" cover (no Category column - ADR 0006). Null if there is no such Product or image.
    /// </summary>
    string? CoverImageUrl
);
