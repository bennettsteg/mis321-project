namespace CraftStore.Web.Contracts;

public record ProductDto(
    int Id,
    string Name,
    decimal Price,
    string CategoryName,
    string Aisle,
    bool InStock
);
