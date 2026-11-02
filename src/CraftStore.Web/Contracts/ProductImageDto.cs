namespace CraftStore.Web.Contracts;

/// <summary>One picture in a Product's gallery (see GLOSSARY.md "Product Image"), in gallery order.</summary>
public record ProductImageDto(string Url, string AltText);
