using System.ComponentModel.DataAnnotations;

namespace CraftStore.Web.Services.Orders;

/// <summary>
/// Checkout input: contact email, shipping address and simulated card. Attributes cover simple rules;
/// <see cref="DemoCard"/> adds checksum and expiry checks. Bound by the Checkout page and re-validated by
/// <see cref="CheckoutService"/>.
/// </summary>
public class CheckoutForm
{
    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter the name to ship to.")]
    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter a street address.")]
    [StringLength(200, ErrorMessage = "Address must be 200 characters or fewer.")]
    public string AddressLine1 { get; set; } = "";

    [StringLength(200, ErrorMessage = "Address must be 200 characters or fewer.")]
    public string? AddressLine2 { get; set; }

    [Required(ErrorMessage = "Enter a city.")]
    [StringLength(100, ErrorMessage = "City must be 100 characters or fewer.")]
    public string City { get; set; } = "";

    [Required(ErrorMessage = "Enter a state.")]
    [RegularExpression("^[A-Za-z]{2}$", ErrorMessage = "Use the two-letter state code, e.g. AL.")]
    public string State { get; set; } = "";

    [Required(ErrorMessage = "Enter a ZIP code.")]
    [RegularExpression(@"^\d{5}(-\d{4})?$", ErrorMessage = "Enter a 5-digit ZIP code, e.g. 35401.")]
    public string PostalCode { get; set; } = "";

    [Required(ErrorMessage = "Enter the name on the card.")]
    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    public string CardName { get; set; } = "";

    [Required(ErrorMessage = "Enter a card number.")]
    public string CardNumber { get; set; } = "";

    [Required(ErrorMessage = "Enter the expiry date.")]
    [RegularExpression(@"^\s*(0[1-9]|1[0-2])\s*/\s*\d{2}\s*$", ErrorMessage = "Enter the expiry as MM/YY.")]
    public string CardExpiry { get; set; } = "";

    [Required(ErrorMessage = "Enter the security code.")]
    [RegularExpression(@"^\d{3,4}$", ErrorMessage = "The security code is 3 or 4 digits.")]
    public string CardCvc { get; set; } = "";
}
