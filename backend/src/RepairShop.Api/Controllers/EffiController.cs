using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairShop.Api.Common;
using RepairShop.Api.Security;
using RepairShop.Application.Contracts;
using RepairShop.Application.Effi;

namespace RepairShop.Api.Controllers;

/// <summary>Effi ERP: parts catalog with stock per branch, parts on orders and sales remissions.</summary>
[ApiController]
[Route("api/v1/effi")]
[Authorize]
public sealed class EffiController : ControllerBase
{
    private readonly EffiService _effi;

    public EffiController(EffiService effi) => _effi = effi;

    // ===== Settings (per shop) =====

    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<EffiSettingsResponse>>> Settings(CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.GetSettingsAsync(CurrentUser.GetShopId(User), ct)));

    [HttpPut("settings")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<ApiResponse<EffiSettingsResponse>>> SaveSettings([FromBody] UpdateEffiSettingsRequest body, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.UpdateSettingsAsync(CurrentUser.GetShopId(User), body, CurrentUser.GetActor(User), ct)));

    // ===== Catalog =====

    /// <summary>Searches Effi articles by reference, barcode or name, with the stock of this shop's warehouse.</summary>
    [HttpGet("articles")]
    public async Task<ActionResult<ApiResponse<List<EffiArticleResponse>>>> Articles([FromQuery] string? q, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.SearchArticlesAsync(CurrentUser.GetShopId(User), q, ct)));

    [HttpGet("customers")]
    [Authorize(Policy = Policies.OrdersWork)]
    public async Task<ActionResult<ApiResponse<List<EffiCustomerResponse>>>> Customers([FromQuery] string? q, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.SearchCustomersAsync(CurrentUser.GetShopId(User), q, ct)));

    [HttpPut("customers/{customerId:guid}/link")]
    [Authorize(Policy = Policies.OrdersWork)]
    public async Task<ActionResult<ApiResponse<int?>>> LinkCustomer(Guid customerId, [FromBody] LinkEffiCustomerRequest body, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.LinkCustomerAsync(CurrentUser.GetShopId(User), customerId, body, CurrentUser.GetActor(User), ct)));

    // ===== Parts on an order =====

    [HttpGet("orders/{orderId:guid}")]
    public async Task<ActionResult<ApiResponse<OrderEffiResponse>>> Order(Guid orderId, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.GetOrderAsync(CurrentUser.GetShopId(User), orderId, ct)));

    [HttpPost("orders/{orderId:guid}/lines")]
    [Authorize(Policy = Policies.OrdersWork)]
    [Idempotent]
    public async Task<ActionResult<ApiResponse<OrderEffiResponse>>> AddLine(Guid orderId, [FromBody] AddEffiLineRequest body, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.AddLineAsync(CurrentUser.GetShopId(User), orderId, body, CurrentUser.GetActor(User), ct)));

    [HttpPut("orders/{orderId:guid}/lines/{lineId:guid}")]
    [Authorize(Policy = Policies.OrdersWork)]
    public async Task<ActionResult<ApiResponse<OrderEffiResponse>>> UpdateLine(Guid orderId, Guid lineId, [FromBody] UpdateEffiLineRequest body, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.UpdateLineAsync(CurrentUser.GetShopId(User), orderId, lineId, body, CurrentUser.GetActor(User), ct)));

    [HttpDelete("orders/{orderId:guid}/lines/{lineId:guid}")]
    [Authorize(Policy = Policies.OrdersWork)]
    public async Task<ActionResult<ApiResponse<OrderEffiResponse>>> RemoveLine(Guid orderId, Guid lineId, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.RemoveLineAsync(CurrentUser.GetShopId(User), orderId, lineId, CurrentUser.GetActor(User), ct)));

    /// <summary>Creates (or retries) the Effi sales remission of the order. Idempotent.</summary>
    [HttpPost("orders/{orderId:guid}/remission")]
    [Authorize(Policy = Policies.OrdersManage)]
    public async Task<ActionResult<ApiResponse<OrderEffiResponse>>> CreateRemission(Guid orderId, CancellationToken ct)
        => Ok(Envelope.Ok(await _effi.CreateRemissionAsync(CurrentUser.GetShopId(User), orderId, CurrentUser.GetActor(User), ct)));
}
