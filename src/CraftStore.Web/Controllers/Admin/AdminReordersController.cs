using System.Security.Claims;
using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Inventory;
using CraftStore.Web.Services.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// Reorders from the Products page (Manager only): request one for a Product, mark it Received (stock goes up) or
/// Cancel it. Every success returns the Product's fresh state, so the page can redraw that one row.
/// </summary>
[Route("api/admin")]
[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]
public class AdminReordersController(IReorderService reorders, IProductAdminService products) : AdminApiController
{
    public const string AlreadyPendingMessage = "This product already has a pending reorder. Mark it received or cancel it first.";
    public const string NotPendingMessage = "That reorder is no longer pending; it was already received or cancelled. Reload to see the latest.";

    [HttpPost("products/{productId:int}/reorders")]
    public async Task<ActionResult<AdminProductDto>> Create(int productId, ReorderCreateRequest request) =>
        await Respond(await reorders.CreateAsync(productId, request.Quantity!.Value, StaffEmail), created: true);

    [HttpPost("reorders/{reorderId:int}/receive")]
    public async Task<ActionResult<AdminProductDto>> Receive(int reorderId) =>
        await Respond(await reorders.ReceiveAsync(reorderId, StaffEmail));

    [HttpPost("reorders/{reorderId:int}/cancel")]
    public async Task<ActionResult<AdminProductDto>> Cancel(int reorderId) =>
        await Respond(await reorders.CancelAsync(reorderId, StaffEmail));

    private string StaffEmail => User.FindFirstValue(ClaimTypes.Email) ?? "unknown";

    private async Task<ActionResult<AdminProductDto>> Respond(ReorderResult result, bool created = false)
    {
        switch (result.Outcome)
        {
            case ReorderOutcome.Done:
                var product = (await products.GetAsync(result.ProductId!.Value))!;
                return created ? StatusCode(StatusCodes.Status201Created, product) : product;
            case ReorderOutcome.AlreadyPending:
                return Conflict(new AdminMessage(AlreadyPendingMessage));
            case ReorderOutcome.NotPending:
                return Conflict(new AdminMessage(NotPendingMessage));
            case ReorderOutcome.InvalidQuantity:
                ModelState.AddModelError(nameof(ReorderCreateRequest.Quantity), "Quantity must be between 1 and 10,000 units.");
                return ValidationProblem(ModelState);
            case ReorderOutcome.ProductNotFound:
                return NotFound(new AdminMessage("No product with that id."));
            default:
                return NotFound(new AdminMessage("No reorder with that id."));
        }
    }
}
