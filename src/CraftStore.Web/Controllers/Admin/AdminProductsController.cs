using System.Security.Claims;
using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Services.Auth;
using CraftStore.Web.Services.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// The Products page (Manager only): list Products and edit their descriptive fields. No create, delete or stock
/// editing. Edits use optimistic concurrency: the body carries the Version the editor loaded, and a stale one gets 409.
/// </summary>
[Route("api/admin/products")]
[Authorize(Policy = StaffAuth.ManagerOnlyPolicy)]
public class AdminProductsController(IProductAdminService products) : AdminApiController
{
    public const string ConflictMessage =
        "This product was changed by someone else after you opened it. Reload to see the latest details, then make your edit again.";

    [HttpGet]
    public Task<AdminProductListResponse> List() => products.ListAsync();

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminProductDto>> Update(int id, ProductEditRequest request)
    {
        var staffEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown";

        switch (await products.UpdateAsync(id, request, staffEmail))
        {
            case ProductEditResult.Saved saved:
                return saved.Product;
            case ProductEditResult.Invalid invalid:
                foreach (var (field, message) in invalid.Errors)
                    ModelState.AddModelError(field, message);
                return ValidationProblem(ModelState);
            case ProductEditResult.Conflict:
                return Conflict(new AdminMessage(ConflictMessage));
            default:
                return NotFound(new AdminMessage("No product with that id."));
        }
    }
}
