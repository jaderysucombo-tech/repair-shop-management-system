using RepairShop.Domain.Common;

namespace RepairShop.Domain.Effi;

/// <summary>
/// A part (or the labor) added to a repair order, taken from the Effi ERP catalog.
/// These lines become the concepts of the Effi sales remission when the repair is finished.
/// </summary>
public sealed class RepairOrderEffiLine : IShopScoped
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid ShopId { get; private set; }
    public Guid RepairOrderId { get; private set; }

    public int EffiArticleId { get; private set; }
    public string? Reference { get; private set; }
    public string Description { get; private set; } = null!;

    public decimal Quantity { get; private set; }

    /// <summary>Unit price before taxes, in COP (Effi prices are tax-exclusive).</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>Effi tax ids applied to this concept, comma separated (e.g. "1").</summary>
    public string? TaxIds { get; private set; }

    public bool IsLabor { get; private set; }

    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private RepairOrderEffiLine() { }

    public RepairOrderEffiLine(
        Guid shopId,
        Guid repairOrderId,
        int effiArticleId,
        string? reference,
        string description,
        decimal quantity,
        decimal unitPrice,
        IEnumerable<int>? taxIds,
        bool isLabor,
        Guid createdByUserId,
        DateTime nowUtc)
    {
        if (repairOrderId == Guid.Empty) throw new DomainException("El repuesto debe pertenecer a una orden.");
        if (effiArticleId <= 0) throw new DomainException("Falta el artículo de Effi.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Falta la descripción del artículo.");
        if (createdByUserId == Guid.Empty) throw new DomainException("Falta el usuario.");

        ShopId = shopId;
        RepairOrderId = repairOrderId;
        EffiArticleId = effiArticleId;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        Description = description.Trim().Length > 255 ? description.Trim()[..255] : description.Trim();
        IsLabor = isLabor;
        CreatedByUserId = createdByUserId;
        CreatedAtUtc = nowUtc;
        SetQuantityAndPrice(quantity, unitPrice);
        TaxIds = NormalizeTaxIds(taxIds);
    }

    public void SetQuantityAndPrice(decimal quantity, decimal unitPrice)
    {
        if (quantity <= 0) throw new DomainException("La cantidad debe ser mayor a 0.");
        if (unitPrice < 0) throw new DomainException("El precio no puede ser negativo.");
        Quantity = quantity;
        UnitPrice = Money.Round(unitPrice);
    }

    public IReadOnlyList<int> GetTaxIds()
        => string.IsNullOrWhiteSpace(TaxIds)
            ? Array.Empty<int>()
            : TaxIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();

    public decimal Subtotal => Money.Round(UnitPrice * Quantity);

    private static string? NormalizeTaxIds(IEnumerable<int>? ids)
    {
        var list = (ids ?? Array.Empty<int>()).Where(x => x > 0).Distinct().OrderBy(x => x).ToList();
        return list.Count == 0 ? null : string.Join(',', list);
    }
}
