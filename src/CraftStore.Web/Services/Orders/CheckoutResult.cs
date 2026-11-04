namespace CraftStore.Web.Services.Orders;

public enum CheckoutOutcome
{
    /// <summary>The Order was saved, stock was reduced and the Cart was cleared.</summary>
    Placed,

    /// <summary>Some fields are missing or wrong; see <see cref="CheckoutResult.Errors"/>. Nothing was saved.</summary>
    Invalid,

    /// <summary>There is nothing in the Cart to check out.</summary>
    EmptyCart,

    /// <summary>Stock no longer covers the Cart (sold out, reduced, or bought by someone else a moment ago). Send the shopper back to the Cart.</summary>
    CartNeedsReview,

    /// <summary>Prices changed after the shopper saw the total. Show the new total and let them confirm again.</summary>
    TotalChanged
}

/// <param name="Errors">Field name (a <see cref="CheckoutForm"/> property) to message, when <see cref="Outcome"/> is Invalid.</param>
public record CheckoutResult(CheckoutOutcome Outcome, string? ConfirmationCode = null, IReadOnlyDictionary<string, string>? Errors = null)
{
    public static CheckoutResult Placed(string code) => new(CheckoutOutcome.Placed, code);
    public static CheckoutResult Invalid(IReadOnlyDictionary<string, string> errors) => new(CheckoutOutcome.Invalid, Errors: errors);
    public static readonly CheckoutResult EmptyCart = new(CheckoutOutcome.EmptyCart);
    public static readonly CheckoutResult CartNeedsReview = new(CheckoutOutcome.CartNeedsReview);
    public static readonly CheckoutResult TotalChanged = new(CheckoutOutcome.TotalChanged);
}
