using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Services.Admin;
using CraftStore.Web.Services.Customers;
using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// The Users page's two read-only lookups (StaffOnly, from the base class): a Customer by exact email, and an Order by
/// its Order Confirmation Code (the only way to find a Guest's Order). Both are POSTs so emails and codes travel in
/// the body and never land in URLs, browser history or access logs; that also puts them behind the antiforgery check.
/// Both are rate-limited per Staff member so neither can be used to guess codes or emails in bulk (ADR 0007).
/// </summary>
[Route("api/admin/lookup")]
[EnableRateLimiting(StaffLookupRateLimit.PolicyName)]
public class AdminLookupController(ICustomerLookupService customers, IOrderLookupService orders) : AdminApiController
{
    public const string CustomerNotFound = "No customer found with that email.";
    public const string OrderNotFound = "No order found with that confirmation code.";

    [HttpPost("customer")]
    public async Task<ActionResult<CustomerLookupResponse>> Customer(CustomerLookupRequest request)
    {
        var customer = await customers.FindByEmailAsync(request.Email);
        if (customer is null)
            return NotFound(new LookupNotFound(CustomerNotFound));

        return new CustomerLookupResponse(customer.Name, customer.Orders.Select(StaffOrderDto.From).ToList());
    }

    [HttpPost("order")]
    public async Task<ActionResult<StaffOrderDto>> Order(OrderLookupRequest request)
    {
        var order = await orders.FindSummaryByConfirmationCodeAsync(request.Code);
        if (order is null)
            return NotFound(new LookupNotFound(OrderNotFound));

        return StaffOrderDto.From(order);
    }
}
