namespace CraftStore.Api.Services.Chat;

/// <summary>Defense-in-depth keyword check on the model's final text, in case the model's own alignment fails - see issue #1.</summary>
public interface IContentBlocklist
{
    bool ContainsBlockedContent(string text);
}
