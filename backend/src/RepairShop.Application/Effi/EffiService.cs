using Microsoft.Extensions.Logging;
using RepairShop.Application.Abstractions;
using RepairShop.Application.Common;
using RepairShop.Application.Contracts;
using RepairShop.Domain.Common;
using RepairShop.Domain.Customers;
using RepairShop.Domain.Effi;
using RepairShop.Domain.RepairOrders;

namespace RepairShop.Application.Effi;

/// <summary>
/// Effi ERP integration: parts catalog with stock per branch, parts on a repair order and the sales
/// remission (remisión de venta) created in Effi when the repair is finished.
/// </summary>
public sealed class EffiService
{
    private const string EntityTypeRepairOrder = "repair_order";

    private readonly IEffiClient _effi;
    private readonly IEffiStore _store;
    private readonly IRepairOrderRepository _orders;
    private readonly ICustomerRepository _customers;
    private readonly IShopRepository _shops;
    private readonly IAuditLog _audit;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<EffiService> _logger;

    public EffiService(
        IEffiClient effi,
        IEffiStore store,
        IRepairOrderRepository orders,
        ICustomerRepository customers,
        IShopRepository shops,
        IAuditLog audit,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        ILogger<EffiService> logger)
    {
        _effi = effi;
        _store = store;
        _orders = orders;
        _customers = customers;
        _shops = shops;
        _audit = audit;
        _uow = uow;
        _clock = clock;
        _logger = logger;
    }

    // ===== Settings =====

    public async Task<EffiSettingsResponse> GetSettingsAsync(Guid shopId, CancellationToken ct)
        => ToResponse(await _store.GetSettingsAsync(shopId, ct));

    public async Task<EffiSettingsResponse> UpdateSettingsAsync(Guid shopId, UpdateEffiSettingsRequest req, Actor actor, CancellationToken ct)
    {
        _ = await _shops.GetByIdAsync(shopId, ct) ?? throw new NotFoundException("Sucursal no encontrada.");
        var now = _clock.UtcNow;
        var settings = await _store.GetSettingsAsync(shopId, ct);
        if (settings is null)
        {
            settings = new ShopEffiSettings(shopId, now);
            await _store.AddSettingsAsync(settings, ct);
        }

        settings.Update(req.Enabled, req.Sucursal, req.Bodega, req.CentroCostos, req.TarifaPrecio, req.FormaPago,
            req.MedioPago, req.CajaSucursal, req.CajaId, req.Vendedor, req.ArticuloManoObra, req.RemissionTrigger, now);

        await _audit.AddAsync(shopId, "shop", shopId, "effi_settings_updated", actor, req, ct);
        await _uow.SaveChangesAsync(ct);
        return ToResponse(settings);
    }

    // ===== Catalog =====

    public async Task<List<EffiArticleResponse>> SearchArticlesAsync(Guid shopId, string? query, CancellationToken ct)
    {
        var settings = await RequireReadySettingsAsync(shopId, ct);
        var q = (query ?? "").Trim();
        if (q.Length < 2) return new List<EffiArticleResponse>();

        var articles = await CallEffi(() => _effi.SearchArticlesAsync(q, 30, ct));
        return articles
            .Select(a => ToResponse(a, settings))
            // Parts available in this shop first, then the rest.
            .OrderByDescending(a => a.StockHere is > 0)
            .ThenBy(a => a.Description, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<List<EffiCustomerResponse>> SearchCustomersAsync(Guid shopId, string? query, CancellationToken ct)
    {
        _ = await RequireReadySettingsAsync(shopId, ct);
        var q = (query ?? "").Trim();
        if (q.Length < 3) return new List<EffiCustomerResponse>();

        var digits = new string(q.Where(char.IsDigit).ToArray());
        var isNumeric = digits.Length >= 5 && digits.Length == q.Count(c => !char.IsWhiteSpace(c) && c != '-' && c != '.' && c != '+');

        var found = new Dictionary<int, EffiCustomer>();
        if (isNumeric)
        {
            foreach (var c in await CallEffi(() => _effi.SearchCustomersAsync(new EffiCustomerQuery(digits, null, null), 20, ct))) found.TryAdd(c.Code, c);
            if (digits.Length >= 7)
                foreach (var c in await CallEffi(() => _effi.SearchCustomersAsync(new EffiCustomerQuery(null, null, digits), 20, ct))) found.TryAdd(c.Code, c);
        }
        else
        {
            foreach (var c in await CallEffi(() => _effi.SearchCustomersAsync(new EffiCustomerQuery(null, q, null), 20, ct))) found.TryAdd(c.Code, c);
        }

        return found.Values.Select(c => new EffiCustomerResponse(c.Code, c.IdNumber, c.Name, c.Phone, c.Email)).ToList();
    }

    public async Task<int?> LinkCustomerAsync(Guid shopId, Guid customerId, LinkEffiCustomerRequest req, Actor actor, CancellationToken ct)
    {
        var customer = await _customers.GetByIdAsync(shopId, customerId, ct) ?? throw new NotFoundException("Cliente no encontrado.");
        if (req.EffiClientCode is int code)
        {
            _ = await RequireReadySettingsAsync(shopId, ct);
            var match = await CallEffi(() => _effi.SearchCustomersAsync(new EffiCustomerQuery(null, null, null, code), 1, ct));
            if (match.Count == 0) throw new DomainException($"El cliente {code} no existe en Effi.");
        }

        customer.LinkEffiClient(req.EffiClientCode, _clock.UtcNow);
        await _audit.AddAsync(shopId, "customer", customer.Id, "effi_client_linked", actor, new { effiClientCode = req.EffiClientCode }, ct);
        await _uow.SaveChangesAsync(ct);
        return customer.EffiClientCode;
    }

    // ===== Parts on an order =====

    public async Task<OrderEffiResponse> GetOrderAsync(Guid shopId, Guid orderId, CancellationToken ct)
    {
        var order = await _orders.GetByIdAsync(shopId, orderId, ct) ?? throw new NotFoundException("Orden no encontrada.");
        return await BuildOrderResponseAsync(shopId, order, ct);
    }

    public async Task<OrderEffiResponse> AddLineAsync(Guid shopId, Guid orderId, AddEffiLineRequest req, Actor actor, CancellationToken ct)
    {
        var settings = await RequireReadySettingsAsync(shopId, ct);
        var order = await RequireEditableOrderAsync(shopId, orderId, ct);

        var articleId = req.EffiArticleId > 0 ? req.EffiArticleId : (req.IsLabor ? settings.ArticuloManoObra ?? 0 : 0);
        if (articleId <= 0) throw new DomainException(req.IsLabor ? "Configure el artículo de mano de obra de Effi en Ajustes." : "Seleccione un artículo de Effi.");

        var article = await CallEffi(() => _effi.GetArticleAsync(articleId, ct))
            ?? throw new DomainException($"El artículo {articleId} no existe en Effi o no está vigente.");

        var price = req.UnitPrice ?? SuggestedPrice(article, settings) ?? 0m;
        var line = new RepairOrderEffiLine(shopId, order.Id, article.Id, article.Reference, article.Description,
            req.Quantity, price, article.TaxIds, req.IsLabor, actor.UserId, _clock.UtcNow);

        await _store.AddLineAsync(line, ct);
        await _audit.AddAsync(shopId, EntityTypeRepairOrder, order.Id, "effi_part_added", actor,
            new { articleId = article.Id, article.Reference, req.Quantity, unitPrice = price, req.IsLabor }, ct);
        await _uow.SaveChangesAsync(ct);
        return await BuildOrderResponseAsync(shopId, order, ct);
    }

    public async Task<OrderEffiResponse> UpdateLineAsync(Guid shopId, Guid orderId, Guid lineId, UpdateEffiLineRequest req, Actor actor, CancellationToken ct)
    {
        var order = await RequireEditableOrderAsync(shopId, orderId, ct);
        var line = await _store.GetLineAsync(shopId, orderId, lineId, ct) ?? throw new NotFoundException("Repuesto no encontrado.");
        line.SetQuantityAndPrice(req.Quantity, req.UnitPrice);
        await _audit.AddAsync(shopId, EntityTypeRepairOrder, order.Id, "effi_part_updated", actor, new { lineId, req.Quantity, req.UnitPrice }, ct);
        await _uow.SaveChangesAsync(ct);
        return await BuildOrderResponseAsync(shopId, order, ct);
    }

    public async Task<OrderEffiResponse> RemoveLineAsync(Guid shopId, Guid orderId, Guid lineId, Actor actor, CancellationToken ct)
    {
        var order = await RequireEditableOrderAsync(shopId, orderId, ct);
        var line = await _store.GetLineAsync(shopId, orderId, lineId, ct) ?? throw new NotFoundException("Repuesto no encontrado.");
        _store.RemoveLine(line);
        await _audit.AddAsync(shopId, EntityTypeRepairOrder, order.Id, "effi_part_removed", actor, new { lineId, line.EffiArticleId, line.Quantity }, ct);
        await _uow.SaveChangesAsync(ct);
        return await BuildOrderResponseAsync(shopId, order, ct);
    }

    // ===== Remission =====

    /// <summary>
    /// Called after an order changes status. Creates the remission when the shop's trigger status is reached.
    /// Never throws: a failure is stored on the remission (visible on the order) and can be retried.
    /// </summary>
    public async Task OnOrderStatusChangedAsync(Guid shopId, Guid orderId, RepairOrderStatus newStatus, Actor actor, CancellationToken ct)
    {
        try
        {
            if (!_effi.IsConfigured) return;
            var settings = await _store.GetSettingsAsync(shopId, ct);
            if (settings is null || !settings.Enabled || settings.RemissionTrigger != newStatus) return;
            await CreateRemissionAsync(shopId, orderId, actor, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Effi remission could not be created for order {OrderId} (shop {ShopId}).", orderId, shopId);
        }
    }

    /// <summary>Creates (or retries) the Effi remission of an order. Idempotent: never creates two remissions.</summary>
    public async Task<OrderEffiResponse> CreateRemissionAsync(Guid shopId, Guid orderId, Actor actor, CancellationToken ct)
    {
        var settings = await RequireReadySettingsAsync(shopId, ct);
        var order = await _orders.GetByIdAsync(shopId, orderId, ct) ?? throw new NotFoundException("Orden no encontrada.");
        if (order.Status == RepairOrderStatus.Cancelled) throw new DomainException("La orden está cancelada.");

        var now = _clock.UtcNow;
        var remission = await _store.GetRemissionAsync(shopId, order.Id, ct);
        if (remission?.IsCreated == true) return await BuildOrderResponseAsync(shopId, order, ct);
        if (remission is null)
        {
            remission = new EffiRemission(shopId, order.Id, now);
            await _store.AddRemissionAsync(remission, ct);
        }

        try
        {
            var lines = await _store.ListLinesAsync(shopId, order.Id, ct);
            if (lines.Count == 0) throw new DomainException("La orden no tiene repuestos ni mano de obra de Effi para remisionar.");

            var customer = await _customers.GetByIdAsync(shopId, order.CustomerId, ct) ?? throw new NotFoundException("Cliente no encontrado.");
            var clientCode = await ResolveClientCodeAsync(customer, now, ct);

            var taxes = (await _effi.GetTaxesAsync(ct)).ToDictionary(t => t.Id);
            var total = 0m;
            foreach (var l in lines)
            {
                total += l.Subtotal;
                foreach (var taxId in l.GetTaxIds())
                {
                    if (!taxes.TryGetValue(taxId, out var tax)) throw new DomainException($"El impuesto {taxId} no existe en Effi.");
                    total += tax.Compute(l.Subtotal, l.Quantity);
                }
            }

            var shop = await _shops.GetByIdAsync(shopId, ct) ?? throw new NotFoundException("Sucursal no encontrada.");
            var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, ResolveTimeZone(shop.TimeZone)));

            var request = new EffiRemissionRequest(
                remission.IdempotencyKey,
                settings.Sucursal,
                settings.Bodega,
                settings.CentroCostos,
                localToday,
                clientCode,
                settings.Vendedor,
                Truncate($"Orden de reparación {order.Code}", 255),
                lines.OrderBy(l => l.IsLabor).ThenBy(l => l.CreatedAtUtc)
                    .Select(l => new EffiRemissionLine(l.EffiArticleId, l.Description, l.Quantity, l.UnitPrice, l.GetTaxIds(), l.IsLabor ? "Mano de obra" : null))
                    .ToList(),
                settings.FormaPago,
                settings.MedioPago,
                settings.CajaSucursal,
                settings.CajaId);

            var created = await _effi.CreateRemissionAsync(request, ct);
            remission.MarkCreated(settings.Sucursal, created.Id, created.Total ?? total, _clock.UtcNow);
            await _audit.AddAsync(shopId, EntityTypeRepairOrder, order.Id, "effi_remission_created", actor,
                new { effiId = created.Id, sucursal = settings.Sucursal, total = remission.Total, created.AlreadyExisted }, ct);
        }
        catch (Exception ex) when (ex is DomainException or EffiApiException or NotFoundException)
        {
            remission.MarkFailed(ex.Message, _clock.UtcNow);
            await _audit.AddAsync(shopId, EntityTypeRepairOrder, order.Id, "effi_remission_failed", actor, new { error = ex.Message }, ct);
        }

        await _uow.SaveChangesAsync(ct);
        return await BuildOrderResponseAsync(shopId, order, ct);
    }

    // ===== Helpers =====

    private async Task<int> ResolveClientCodeAsync(Customer customer, DateTime now, CancellationToken ct)
    {
        if (customer.EffiClientCode is int linked) return linked;

        // Try to find the customer in Effi by ID number, then by mobile phone. Only an unambiguous match is linked.
        if (!string.IsNullOrWhiteSpace(customer.DocumentNumber))
        {
            var byDoc = await _effi.SearchCustomersAsync(new EffiCustomerQuery(customer.DocumentNumber, null, null), 2, ct);
            if (byDoc.Count == 1)
            {
                customer.LinkEffiClient(byDoc[0].Code, now);
                return byDoc[0].Code;
            }
        }

        var phoneDigits = new string((customer.Phone ?? "").Where(char.IsDigit).ToArray());
        if (phoneDigits.Length >= 7)
        {
            var tail = phoneDigits.Length > 10 ? phoneDigits[^10..] : phoneDigits;
            var byPhone = await _effi.SearchCustomersAsync(new EffiCustomerQuery(null, null, tail), 2, ct);
            if (byPhone.Count == 1)
            {
                customer.LinkEffiClient(byPhone[0].Code, now);
                return byPhone[0].Code;
            }
        }

        throw new DomainException("El cliente no está vinculado a Effi. Búsquelo y vincúlelo desde la orden, o créelo primero en Effi.");
    }

    private async Task<RepairShop.Domain.RepairOrders.RepairOrder> RequireEditableOrderAsync(Guid shopId, Guid orderId, CancellationToken ct)
    {
        var order = await _orders.GetByIdAsync(shopId, orderId, ct) ?? throw new NotFoundException("Orden no encontrada.");
        if (order.IsFinal) throw new DomainException("La orden ya está cerrada.");
        var remission = await _store.GetRemissionAsync(shopId, orderId, ct);
        if (remission?.IsCreated == true) throw new DomainException("La remisión ya fue creada en Effi: los repuestos no se pueden modificar.");
        return order;
    }

    private async Task<ShopEffiSettings> RequireReadySettingsAsync(Guid shopId, CancellationToken ct)
    {
        if (!_effi.IsConfigured) throw new DomainException("La integración con Effi no está configurada en el servidor (falta la API key).");
        var settings = await _store.GetSettingsAsync(shopId, ct);
        if (settings is null || !settings.Enabled) throw new DomainException("Active y configure Effi para esta sucursal en Ajustes → Effi.");
        return settings;
    }

    private async Task<OrderEffiResponse> BuildOrderResponseAsync(Guid shopId, RepairShop.Domain.RepairOrders.RepairOrder order, CancellationToken ct)
    {
        var settings = await _store.GetSettingsAsync(shopId, ct);
        var lines = await _store.ListLinesAsync(shopId, order.Id, ct);
        var remission = await _store.GetRemissionAsync(shopId, order.Id, ct);
        var customer = await _customers.GetByIdAsync(shopId, order.CustomerId, ct);

        var lineDtos = lines
            .OrderBy(l => l.IsLabor).ThenBy(l => l.CreatedAtUtc)
            .Select(l => new EffiLineResponse(l.Id, l.EffiArticleId, l.Reference, l.Description, l.Quantity, l.UnitPrice, l.Subtotal, l.GetTaxIds(), l.IsLabor, l.CreatedAtUtc))
            .ToList();

        return new OrderEffiResponse(
            Enabled: _effi.IsConfigured && settings?.Enabled == true,
            CustomerEffiCode: customer?.EffiClientCode,
            Lines: lineDtos,
            LinesSubtotal: Money.Round(lineDtos.Sum(l => l.Subtotal)),
            Locked: order.IsFinal || remission?.IsCreated == true,
            Remission: remission is null ? null : new EffiRemissionResponse(remission.Status, remission.EffiRemissionId, remission.EffiSucursal,
                remission.Total, remission.LastError, remission.Attempts, remission.UpdatedAtUtc));
    }

    private EffiSettingsResponse ToResponse(ShopEffiSettings? s)
        => s is null
            ? new EffiSettingsResponse(_effi.IsConfigured, false, 0, 0, 0, null, 0, null, null, null, null, null, RepairOrderStatus.Ready)
            : new EffiSettingsResponse(_effi.IsConfigured, s.Enabled, s.Sucursal, s.Bodega, s.CentroCostos, s.TarifaPrecio, s.FormaPago,
                s.MedioPago, s.CajaSucursal, s.CajaId, s.Vendedor, s.ArticuloManoObra, s.RemissionTrigger);

    internal static EffiArticleResponse ToResponse(EffiArticle a, ShopEffiSettings settings)
    {
        var stock = a.Stock
            .Select(s => new EffiStockResponse(s.Sucursal, s.SucursalName, s.Bodega, s.BodegaName, s.Stock,
                s.Sucursal == settings.Sucursal && s.Bodega == settings.Bodega))
            .ToList();
        decimal? here = a.ManagesStock ? stock.Where(s => s.IsThisShop).Sum(s => s.Stock) : null;
        return new EffiArticleResponse(a.Id, a.Reference, a.Description, a.Brand, a.Category, a.ManagesStock,
            SuggestedPrice(a, settings), a.TaxIds, here, stock);
    }

    internal static decimal? SuggestedPrice(EffiArticle a, ShopEffiSettings settings)
    {
        if (a.Prices.Count == 0) return null;
        var preferred = settings.TarifaPrecio is int t ? a.Prices.FirstOrDefault(p => p.Tarifa == t) : null;
        return (preferred ?? a.Prices[0]).Price;
    }

    private static async Task<T> CallEffi<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (EffiApiException ex)
        {
            throw new DomainException($"Effi respondió con un error: {ex.Message}");
        }
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("America/Bogota"); }
    }

    private static string Truncate(string s, int max) => s.Length > max ? s[..max] : s;
}
