namespace CraftStore.Web.Models;

/// <summary>Store policy content (e.g. returns) sourced by the AI Chat Assistant's getReturnPolicy tool.</summary>
public class PolicyDocument
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public required string Title { get; set; }
    public required string Content { get; set; }
}
