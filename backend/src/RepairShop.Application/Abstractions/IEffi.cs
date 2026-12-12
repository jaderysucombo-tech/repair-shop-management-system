using RepairShop.Domain.Effi;

namespace RepairShop.Application.Abstractions;

/// <summary>Effi ERP REST API (https://effi.com.co/api). Effi is the only source of stock, customers and billing.</summary>
public interface IEffiClient
{
    /// <summary>False when no API key is configured (the integration is then disabled).</summary>
    bool IsConfigured { get; }

    Task<IReadOnlyList<EffiArticle>> SearchArticlesAsync(string query, int max, CancellationToken ct);
    Task<EffiArticle?> GetArticleAsync(int id, CancellationToken ct);

    Task<IReadOnlyList<EffiCustomer>> SearchCustomersAsync(EffiCustomerQuery query, int max, CancellationToken ct);

    Task<IReadOnlyList<EffiTax>> GetTaxesAsync(CancellationToken ct);

    /// <summary>Creates a sales remission (POST api/remision_v). Throws <see cref="EffiApiException"/> with Effi's message on rejection.</summary>
    Task<EffiCreatedDocument> CreateRemissionAsync(EffiRemissionRequest request, CancellationToken ct);
}

public sealed record EffiPrice(int? Tarifa, string? TarifaName, decimal Price);
public sealed record EffiWarehouseStock(int Sucursal, string? SucursalName, int Bodega, string? BodegaName, decimal Stock);

public sealed record EffiArticle(
    int Id,
    string? Reference,
    string Description,
    string? Brand,
    string? Category,
    bool ManagesStock,
    IReadOnlyList<EffiPrice> Prices,
    IReadOnlyList<int> TaxIds,
    IReadOnlyList<EffiWarehouseStock> Stock);

/// <summary>An Effi tax. Percentage taxes apply to the line subtotal; fixed taxes are a value per unit.</summary>
public sealed record EffiTax(int Id, string Name, bool IsPercentage, decimal Value)
{
    public decimal Compute(decimal subtotal, decimal quantity)
        => IsPercentage ? decimal.Round(subtotal * Value / 100m, 2, MidpointRounding.AwayFromZero) : decimal.Round(Value * quantity, 2, MidpointRounding.AwayFromZero);
}

public sealed record EffiCustomerQuery(string? Number, string? Name, string? Phone, int? Code = null);

public sealed record EffiCustomer(int Code, string? IdNumber, string Name, string? Phone, string? Email);

public sealed record EffiRemissionLine(int ArticleId, string Description, decimal Quantity, decimal UnitPrice, IReadOnlyList<int> TaxIds, string? Note);

public sealed record EffiRemissionRequest(
    string IdempotencyKey,
    int Sucursal,
    int Bodega,
    int CentroCostos,
    DateOnly DeliveryDate,
    int ClientCode,
    int? Vendedor,
    string? Observation,
    IReadOnlyList<EffiRemissionLine> Lines,
    int FormaPago,
    int? MedioPago,
    int? CajaSucursal,
    int? CajaId);

/// <summary>Result of a create call. <see cref="AlreadyExisted"/> = Effi answered 409 for the idempotency key.</summary>
public sealed record EffiCreatedDocument(string? Id, decimal? Total, bool AlreadyExisted, string? RawResponse);

public sealed class EffiApiException : Exception
{
    public int? StatusCode { get; }
    public EffiApiException(string message, int? statusCode = null, Exception? inner = null) : base(message, inner) => StatusCode = statusCode;
}

public interface IEffiStore
{
    Task<ShopEffiSettings?> GetSettingsAsync(Guid shopId, CancellationToken ct);
    Task AddSettingsAsync(ShopEffiSettings settings, CancellationToken ct);

    Task<List<RepairOrderEffiLine>> ListLinesAsync(Guid shopId, Guid orderId, CancellationToken ct);
    Task<RepairOrderEffiLine?> GetLineAsync(Guid shopId, Guid orderId, Guid lineId, CancellationToken ct);
    Task AddLineAsync(RepairOrderEffiLine line, CancellationToken ct);
    void RemoveLine(RepairOrderEffiLine line);

    Task<EffiRemission?> GetRemissionAsync(Guid shopId, Guid orderId, CancellationToken ct);
    Task AddRemissionAsync(EffiRemission remission, CancellationToken ct);
}
