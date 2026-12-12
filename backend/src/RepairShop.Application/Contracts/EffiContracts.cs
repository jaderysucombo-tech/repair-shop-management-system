using RepairShop.Domain.Effi;
using RepairShop.Domain.RepairOrders;

namespace RepairShop.Application.Contracts;

public sealed record EffiSettingsResponse(
    bool ApiConfigured,
    bool Enabled,
    int Sucursal,
    int Bodega,
    int CentroCostos,
    int? TarifaPrecio,
    int FormaPago,
    int? MedioPago,
    int? CajaSucursal,
    int? CajaId,
    int? Vendedor,
    int? ArticuloManoObra,
    RepairOrderStatus RemissionTrigger);

public sealed record UpdateEffiSettingsRequest(
    bool Enabled,
    int Sucursal,
    int Bodega,
    int CentroCostos,
    int? TarifaPrecio,
    int FormaPago,
    int? MedioPago,
    int? CajaSucursal,
    int? CajaId,
    int? Vendedor,
    int? ArticuloManoObra,
    RepairOrderStatus RemissionTrigger = RepairOrderStatus.Ready);

public sealed record EffiArticleResponse(
    int Id,
    string? Reference,
    string Description,
    string? Brand,
    string? Category,
    bool ManagesStock,
    decimal? SuggestedPrice,
    IReadOnlyList<int> TaxIds,
    /// <summary>Stock in this shop's Effi warehouse (null when the article has no stock control).</summary>
    decimal? StockHere,
    IReadOnlyList<EffiStockResponse> Stock);

public sealed record EffiStockResponse(int Sucursal, string? SucursalName, int Bodega, string? BodegaName, decimal Stock, bool IsThisShop);

public sealed record EffiCustomerResponse(int Code, string? IdNumber, string Name, string? Phone, string? Email);

public sealed record AddEffiLineRequest(int EffiArticleId, decimal Quantity, decimal? UnitPrice, bool IsLabor = false);
public sealed record UpdateEffiLineRequest(decimal Quantity, decimal UnitPrice);

public sealed record EffiLineResponse(
    Guid Id,
    int EffiArticleId,
    string? Reference,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Subtotal,
    IReadOnlyList<int> TaxIds,
    bool IsLabor,
    DateTime CreatedAtUtc);

public sealed record EffiRemissionResponse(
    EffiRemissionStatus Status,
    string? EffiRemissionId,
    int? EffiSucursal,
    decimal? Total,
    string? LastError,
    int Attempts,
    DateTime UpdatedAtUtc);

public sealed record OrderEffiResponse(
    bool Enabled,
    int? CustomerEffiCode,
    IReadOnlyList<EffiLineResponse> Lines,
    decimal LinesSubtotal,
    bool Locked,
    EffiRemissionResponse? Remission);

public sealed record LinkEffiCustomerRequest(int? EffiClientCode);
