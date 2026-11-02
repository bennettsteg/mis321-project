namespace CraftStore.Web.Contracts;

public record CategoryDto(
    int Id,
    string Name,
    /// <summary>
    /// URL of the Primary Image (see GLOSSARY.md) of this Category's lowest-Id Product, used as the Landing
    /// Page's "Shop by category" cover picture (no new Category column - see ADR 0006). Null if the Category
    /// has no Products, or its lowest-Id Product has no Primary Image.
    /// </summary>
    string? CoverImageUrl
);
