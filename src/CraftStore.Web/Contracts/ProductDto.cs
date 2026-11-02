namespace CraftStore.Web.Contracts;

public record ProductDto(
    int Id,
    string Name,
    decimal Price,
    string CategoryName,
    string Aisle,
    bool InStock,
    /// <summary>URL of the Product's Primary Image (see GLOSSARY.md), or null if it has no pictures.</summary>
    string? PrimaryImageUrl
);
