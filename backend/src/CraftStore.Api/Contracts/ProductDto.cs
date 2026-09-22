namespace CraftStore.Api.Contracts;

public record ProductDto(
    int Id,
    string Name,
    decimal Price,
    string CategoryName,
    string Aisle,
    bool InStock
);
