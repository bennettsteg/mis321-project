namespace CraftStore.Web.Services.Orders;

public enum CheckoutFailure
{
    EmptyCart,

    /// <summary>At least one line asks for more than the store has.</summary>
    InsufficientStock,

    /// <summary>The Guest gave no contact details, or the signed-in Customer no longer exists.</summary>
    MissingContact
}

public record CheckoutResult(string? ConfirmationCode, CheckoutFailure? Failure, IReadOnlyList<string> ShortProducts)
{
    public bool Success => Failure is null;

    public static CheckoutResult Placed(string code) => new(code, null, []);
    public static CheckoutResult Failed(CheckoutFailure failure, IReadOnlyList<string>? shortProducts = null) =>
        new(null, failure, shortProducts ?? []);
}
