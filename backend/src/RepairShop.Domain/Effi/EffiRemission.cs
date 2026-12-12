using RepairShop.Domain.Common;

namespace RepairShop.Domain.Effi;

public enum EffiRemissionStatus
{
    Pending = 0,
    Created = 1,
    Failed = 2
}

/// <summary>
/// The Effi sales remission (remisión de venta) generated for a finished repair order. One per order.
/// The idempotency key guarantees that retries never create a second remission in Effi.
/// </summary>
public sealed class EffiRemission : IShopScoped
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ShopId { get; private set; }
    public Guid RepairOrderId { get; private set; }

    public string IdempotencyKey { get; private set; } = null!;
    public EffiRemissionStatus Status { get; private set; } = EffiRemissionStatus.Pending;

    public int? EffiSucursal { get; private set; }
    public string? EffiRemissionId { get; private set; }
    public decimal? Total { get; private set; }

    public string? LastError { get; private set; }
    public int Attempts { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private EffiRemission() { }

    public EffiRemission(Guid shopId, Guid repairOrderId, DateTime nowUtc)
    {
        if (repairOrderId == Guid.Empty) throw new DomainException("Falta la orden.");
        ShopId = shopId;
        RepairOrderId = repairOrderId;
        // Effi accepts 8 to 36 chars: letters, digits, '.', '-', '_' or ':'.
        IdempotencyKey = $"ro-{repairOrderId:N}";
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public bool IsCreated => Status == EffiRemissionStatus.Created;

    public void MarkCreated(int sucursal, string? effiId, decimal? total, DateTime nowUtc)
    {
        Status = EffiRemissionStatus.Created;
        EffiSucursal = sucursal;
        EffiRemissionId = effiId;
        Total = total;
        LastError = null;
        Attempts++;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkFailed(string error, DateTime nowUtc)
    {
        if (IsCreated) return;
        Status = EffiRemissionStatus.Failed;
        LastError = error.Length > 1000 ? error[..1000] : error;
        Attempts++;
        UpdatedAtUtc = nowUtc;
    }
}
