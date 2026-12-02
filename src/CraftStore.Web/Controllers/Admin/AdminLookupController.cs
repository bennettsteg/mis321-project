using CraftStore.Web.Contracts.Admin;
using CraftStore.Web.Services.Admin;
using CraftStore.Web.Services.Customers;
using CraftStore.Web.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CraftStore.Web.Controllers.Admin;

/// <summary>
/// The Users page's read-only lookups (StaffOnly): Customer by exact email, Order by Order Confirmation Code (the
/// only way to find a Guest Order). POSTs, so emails and codes stay out of URLs, history and logs and get
/// antiforgery checks. Rate-limited per Staff member to prevent bulk guessing (ADR 0007).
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
            return NotFound(new AdminMessage(CustomerNotFound));

        return new CustomerLookupResponse(customer.Name, customer.Orders.Select(StaffOrderDto.From).ToList());
    }

    [HttpPost("order")]
    public async Task<ActionResult<StaffOrderDto>> Order(OrderLookupRequest request)
    {
        var order = await orders.FindSummaryByConfirmationCodeAsync(request.Code);
        if (order is null)
            return NotFound(new AdminMessage(OrderNotFound));

        return StaffOrderDto.From(order);
    }
}
