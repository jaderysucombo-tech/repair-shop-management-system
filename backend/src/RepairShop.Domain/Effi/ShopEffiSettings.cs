using RepairShop.Domain.Common;
using RepairShop.Domain.RepairOrders;

namespace RepairShop.Domain.Effi;

/// <summary>
/// How a shop (sede) maps to Effi ERP: which Effi branch and warehouse its parts come from, and the
/// defaults used to create the sales remission (remisión de venta) when a repair is finished.
/// The API key itself is global (server configuration), never stored here.
/// </summary>
public sealed class ShopEffiSettings
{
    public Guid ShopId { get; private set; }

    public bool Enabled { get; private set; }

    // Effi ids (Effi uses integers; a warehouse key is sucursal + bodega).
    public int Sucursal { get; private set; }
    public int Bodega { get; private set; }
    public int CentroCostos { get; private set; }

    /// <summary>Effi price list (tarifa) used to suggest part prices. Null = first price returned by Effi.</summary>
    public int? TarifaPrecio { get; private set; }

    /// <summary>Effi payment term (forma de pago). A credit term leaves the balance to be collected in Effi.</summary>
    public int FormaPago { get; private set; }

    /// <summary>Optional means of payment (medio de pago) + cash box, required by Effi for cash (contado) terms.</summary>
    public int? MedioPago { get; private set; }
    public int? CajaSucursal { get; private set; }
    public int? CajaId { get; private set; }

    /// <summary>Optional Effi employee code used as salesperson (vendedor).</summary>
    public int? Vendedor { get; private set; }

    /// <summary>Optional Effi service article used for the labor line (mano de obra).</summary>
    public int? ArticuloManoObra { get; private set; }

    /// <summary>Order status that triggers the remission. Ready (repair finished) by default.</summary>
    public RepairOrderStatus RemissionTrigger { get; private set; } = RepairOrderStatus.Ready;

    public DateTime UpdatedAtUtc { get; private set; }

    private ShopEffiSettings() { }

    public ShopEffiSettings(Guid shopId, DateTime nowUtc)
    {
        if (shopId == Guid.Empty) throw new DomainException("Falta la sucursal.");
        ShopId = shopId;
        UpdatedAtUtc = nowUtc;
    }

    public void Update(
        bool enabled,
        int sucursal,
        int bodega,
        int centroCostos,
        int? tarifaPrecio,
        int formaPago,
        int? medioPago,
        int? cajaSucursal,
        int? cajaId,
        int? vendedor,
        int? articuloManoObra,
        RepairOrderStatus remissionTrigger,
        DateTime nowUtc)
    {
        if (remissionTrigger is not (RepairOrderStatus.Ready or RepairOrderStatus.Delivered))
            throw new DomainException("La remisión solo puede crearse al pasar a Listo o a Entregado.");
        if (enabled)
        {
            if (sucursal <= 0) throw new DomainException("Indique la sucursal de Effi.");
            if (bodega <= 0) throw new DomainException("Indique la bodega de Effi.");
            if (centroCostos <= 0) throw new DomainException("Indique el centro de costos de Effi.");
            if (formaPago <= 0) throw new DomainException("Indique la forma de pago de Effi.");
        }
        if (medioPago is not null && (cajaSucursal is null || cajaId is null))
            throw new DomainException("Si indica un medio de pago, indique también la caja (sucursal e id).");

        Enabled = enabled;
        Sucursal = sucursal;
        Bodega = bodega;
        CentroCostos = centroCostos;
        TarifaPrecio = tarifaPrecio is > 0 ? tarifaPrecio : null;
        FormaPago = formaPago;
        MedioPago = medioPago is > 0 ? medioPago : null;
        CajaSucursal = MedioPago is null ? null : cajaSucursal;
        CajaId = MedioPago is null ? null : cajaId;
        Vendedor = vendedor is > 0 ? vendedor : null;
        ArticuloManoObra = articuloManoObra is > 0 ? articuloManoObra : null;
        RemissionTrigger = remissionTrigger;
        UpdatedAtUtc = nowUtc;
    }
}
