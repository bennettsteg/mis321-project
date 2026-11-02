using System.Globalization;
using CraftStore.Web.Services.Carts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CraftStore.Web.Pages;

/// <summary>
/// The Cart page. Every change is a plain POST form (antiforgery-validated by Razor Pages) that redirects back,
/// so the page works without JavaScript and a refresh never repeats an action.
/// </summary>
public class CartModel(ICartService cartService) : PageModel
{
    public const string NoticeKey = "CartNotice";

    public CartView Cart { get; private set; } = CartView.Empty;

    public async Task OnGetAsync() =>
        Cart = await cartService.GetCartAsync(CartCookie.OwnerOf(HttpContext));

    /// <summary>
    /// Add-to-cart from any page; <paramref name="returnUrl"/> (a local URL, e.g. the filtered catalog or the
    /// Product Detail Page) is where the shopper lands next. <paramref name="quantity"/> is the Product Detail
    /// Page's quantity picker (ticket #19) - most callers (e.g. the catalog card) omit it and get the default of 1.
    /// </summary>
    public async Task<IActionResult> OnPostAddAsync(int productId, string? returnUrl, int quantity = 1)
    {
        var owner = await CartCookie.OwnerForWriteAsync(HttpContext, cartService);
        var change = await cartService.AddAsync(owner, productId, Math.Max(quantity, 1));

        switch (change)
        {
            case CartChange.Applied:
                TempData[NoticeKey] = "Added to your cart.";
                break;
            case CartChange.CappedAtStock:
                TempData[NoticeKey] = await CappedNoticeAsync(owner, productId);
                break;
            case CartChange.OutOfStock:
                TempData[NoticeKey] = "That product is out of stock.";
                break;
            case CartChange.ProductNotFound:
                TempData[NoticeKey] = "That product is no longer available.";
                break;
        }

        return RedirectBack(returnUrl);
    }

    public async Task<IActionResult> OnPostUpdateAsync(int productId, int quantity)
    {
        if (!ModelState.IsValid)
        {
            TempData[NoticeKey] = "Enter a whole number for the quantity.";
            return RedirectToPage();
        }

        var owner = CartCookie.OwnerOf(HttpContext);
        var change = await cartService.SetQuantityAsync(owner, productId, quantity);
        TempData[NoticeKey] = change switch
        {
            CartChange.CappedAtStock => await CappedNoticeAsync(owner, productId),
            CartChange.OutOfStock => "That product is out of stock, so it was removed from your cart.",
            CartChange.ProductNotFound => "That product is no longer available, so it was removed from your cart.",
            _ => null
        };

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoveAsync(int productId)
    {
        await cartService.RemoveAsync(CartCookie.OwnerOf(HttpContext), productId);
        return RedirectToPage();
    }

    private async Task<string> CappedNoticeAsync(CartOwner owner, int productId)
    {
        var line = (await cartService.GetCartAsync(owner)).Lines.FirstOrDefault(l => l.ProductId == productId);
        return line is null
            ? "Your cart was limited to the stock available."
            : string.Create(CultureInfo.InvariantCulture, $"Only {line.Quantity} of {line.Name} available, so your cart holds {line.Quantity}.");
    }

    private IActionResult RedirectBack(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToPage();
}
