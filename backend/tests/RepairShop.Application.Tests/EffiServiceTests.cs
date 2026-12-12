using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RepairShop.Application.Abstractions;
using RepairShop.Application.Common;
using RepairShop.Application.Contracts;
using RepairShop.Application.Effi;
using RepairShop.Domain.Common;
using RepairShop.Domain.Customers;
using RepairShop.Domain.Effi;
using RepairShop.Domain.RepairOrders;
using RepairShop.Domain.Shops;

namespace RepairShop.Application.Tests;

public class EffiServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 21, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Tech = new(Guid.NewGuid(), "tech@local", "Technician");

    private readonly Shop _shop = new("Licuadora la 25", null, null, "Pereira", "CO", Now);
    private readonly Customer _customer;
    private readonly RepairOrder _order;
    private readonly FakeEffiStore _store = new();
    private readonly Mock<IEffiClient> _effi = new();
    private readonly EffiService _service;

    private static readonly EffiArticle Motor = new(
        Id: 101, Reference: "MOT-OST-01", Description: "Motor licuadora Oster", Brand: "Oster", Category: "Repuestos",
        ManagesStock: true,
        Prices: new[] { new EffiPrice(1, "General", 50000m), new EffiPrice(2, "Taller", 42000m) },
        TaxIds: new[] { 1 },
        Stock: new[]
        {
            new EffiWarehouseStock(1, "Licuadora la 25", 1, "Principal", 3m),
            new EffiWarehouseStock(2, "licuadora la 21", 1, "licuadora la 21", 0m)
        });

    public EffiServiceTests()
    {
        _customer = new Customer(_shop.Id, "Ana Gómez", "3001234567", null, Now);
        _customer.UpdateFiscal(CustomerDocumentType.CedulaCiudadania, "1088123456", CustomerTaxCondition.ConsumidorFinal, Now);
        _order = new RepairOrder(_shop.Id, _customer.Id, Guid.NewGuid(), "No enciende", null, Now);

        var settings = new ShopEffiSettings(_shop.Id, Now);
        settings.Update(true, sucursal: 1, bodega: 1, centroCostos: 1, tarifaPrecio: 2, formaPago: 6, medioPago: null,
            cajaSucursal: null, cajaId: null, vendedor: null, articuloManoObra: 900, RepairOrderStatus.Ready, Now);
        _store.Settings = settings;

        _effi.SetupGet(x => x.IsConfigured).Returns(true);
        _effi.Setup(x => x.GetArticleAsync(101, It.IsAny<CancellationToken>())).ReturnsAsync(Motor);
        _effi.Setup(x => x.GetTaxesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new EffiTax(1, "IVA 19%", true, 19m) });

        var orders = new Mock<IRepairOrderRepository>();
        orders.Setup(x => x.GetByIdAsync(_shop.Id, _order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_order);
        var customers = new Mock<ICustomerRepository>();
        customers.Setup(x => x.GetByIdAsync(_shop.Id, _customer.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_customer);
        var shops = new Mock<IShopRepository>();
        shops.Setup(x => x.GetByIdAsync(_shop.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_shop);
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(x => x.UtcNow).Returns(Now);

        _service = new EffiService(_effi.Object, _store, orders.Object, customers.Object, shops.Object,
            Mock.Of<IAuditLog>(), Mock.Of<IUnitOfWork>(), clock.Object, NullLogger<EffiService>.Instance);
    }

    [Fact]
    public async Task Search_shows_stock_of_this_shop_warehouse_and_price_of_configured_tarifa()
    {
        _effi.Setup(x => x.SearchArticlesAsync("motor", It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(new[] { Motor });

        var result = await _service.SearchArticlesAsync(_shop.Id, "motor", CancellationToken.None);

        result.Should().ContainSingle();
        result[0].StockHere.Should().Be(3m);
        result[0].SuggestedPrice.Should().Be(42000m);
        result[0].Stock.Single(s => s.IsThisShop).BodegaName.Should().Be("Principal");
    }

    [Fact]
    public async Task Adding_a_part_uses_effi_description_taxes_and_suggested_price()
    {
        var res = await _service.AddLineAsync(_shop.Id, _order.Id, new AddEffiLineRequest(101, 2m, null), Tech, CancellationToken.None);

        var line = res.Lines.Should().ContainSingle().Subject;
        line.Description.Should().Be("Motor licuadora Oster");
        line.UnitPrice.Should().Be(42000m);
        line.Subtotal.Should().Be(84000m);
        line.TaxIds.Should().Equal(1);
        res.LinesSubtotal.Should().Be(84000m);
    }

    [Fact]
    public async Task Remission_is_created_when_order_reaches_trigger_status_and_links_customer_by_document()
    {
        await _service.AddLineAsync(_shop.Id, _order.Id, new AddEffiLineRequest(101, 1m, 50000m), Tech, CancellationToken.None);
        _effi.Setup(x => x.SearchCustomersAsync(It.Is<EffiCustomerQuery>(q => q.Number == "1088123456"), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new EffiCustomer(77, "1088123456", "Ana Gómez", "3001234567", null) });
        EffiRemissionRequest? sent = null;
        _effi.Setup(x => x.CreateRemissionAsync(It.IsAny<EffiRemissionRequest>(), It.IsAny<CancellationToken>()))
            .Callback<EffiRemissionRequest, CancellationToken>((r, _) => sent = r)
            .ReturnsAsync(new EffiCreatedDocument("345", null, false, "{}"));

        await _service.OnOrderStatusChangedAsync(_shop.Id, _order.Id, RepairOrderStatus.Ready, Tech, CancellationToken.None);

        sent.Should().NotBeNull();
        sent!.Sucursal.Should().Be(1);
        sent.Bodega.Should().Be(1);
        sent.ClientCode.Should().Be(77);
        sent.IdempotencyKey.Should().HaveLength(35);
        sent.Lines.Should().ContainSingle(l => l.ArticleId == 101 && l.UnitPrice == 50000m && l.TaxIds.Contains(1));
        _customer.EffiClientCode.Should().Be(77);
        _store.Remission!.Status.Should().Be(EffiRemissionStatus.Created);
        _store.Remission.EffiRemissionId.Should().Be("345");
        _store.Remission.Total.Should().Be(59500m); // 50.000 + IVA 19 %
    }

    [Fact]
    public async Task Other_statuses_do_not_create_a_remission()
    {
        await _service.OnOrderStatusChangedAsync(_shop.Id, _order.Id, RepairOrderStatus.InProgress, Tech, CancellationToken.None);

        _store.Remission.Should().BeNull();
        _effi.Verify(x => x.CreateRemissionAsync(It.IsAny<EffiRemissionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Order_without_parts_records_a_failed_remission_that_can_be_retried()
    {
        var res = await _service.CreateRemissionAsync(_shop.Id, _order.Id, Tech, CancellationToken.None);

        res.Remission!.Status.Should().Be(EffiRemissionStatus.Failed);
        res.Remission.LastError.Should().Contain("no tiene repuestos");
        _effi.Verify(x => x.CreateRemissionAsync(It.IsAny<EffiRemissionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Effi_rejection_is_stored_and_parts_stay_editable()
    {
        _customer.LinkEffiClient(77, Now);
        await _service.AddLineAsync(_shop.Id, _order.Id, new AddEffiLineRequest(101, 1m, 50000m), Tech, CancellationToken.None);
        _effi.Setup(x => x.CreateRemissionAsync(It.IsAny<EffiRemissionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EffiApiException("No hay existencias suficientes en la bodega.", 400));

        var res = await _service.CreateRemissionAsync(_shop.Id, _order.Id, Tech, CancellationToken.None);

        res.Remission!.Status.Should().Be(EffiRemissionStatus.Failed);
        res.Remission.LastError.Should().Contain("existencias");
        res.Locked.Should().BeFalse();
    }

    [Fact]
    public async Task Parts_are_locked_once_the_remission_exists()
    {
        _customer.LinkEffiClient(77, Now);
        await _service.AddLineAsync(_shop.Id, _order.Id, new AddEffiLineRequest(101, 1m, 50000m), Tech, CancellationToken.None);
        _effi.Setup(x => x.CreateRemissionAsync(It.IsAny<EffiRemissionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EffiCreatedDocument("1", 59500m, false, "{}"));
        (await _service.CreateRemissionAsync(_shop.Id, _order.Id, Tech, CancellationToken.None)).Locked.Should().BeTrue();

        var act = () => _service.AddLineAsync(_shop.Id, _order.Id, new AddEffiLineRequest(101, 1m, null), Tech, CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*remisión ya fue creada*");
    }

    [Fact]
    public async Task Without_api_key_the_integration_is_disabled()
    {
        _effi.SetupGet(x => x.IsConfigured).Returns(false);

        var res = await _service.GetOrderAsync(_shop.Id, _order.Id, CancellationToken.None);
        res.Enabled.Should().BeFalse();

        var act = () => _service.SearchArticlesAsync(_shop.Id, "motor", CancellationToken.None);
        await act.Should().ThrowAsync<DomainException>().WithMessage("*API key*");
    }

    [Fact]
    public void Settings_require_effi_ids_when_enabled()
    {
        var s = new ShopEffiSettings(Guid.NewGuid(), Now);
        var act = () => s.Update(true, 0, 1, 1, null, 1, null, null, null, null, null, RepairOrderStatus.Ready, Now);
        act.Should().Throw<DomainException>().WithMessage("*sucursal*");

        var badTrigger = () => s.Update(false, 0, 0, 0, null, 0, null, null, null, null, null, RepairOrderStatus.InProgress, Now);
        badTrigger.Should().Throw<DomainException>();
    }

    private sealed class FakeEffiStore : IEffiStore
    {
        public ShopEffiSettings? Settings { get; set; }
        public List<RepairOrderEffiLine> Lines { get; } = new();
        public EffiRemission? Remission { get; private set; }

        public Task<ShopEffiSettings?> GetSettingsAsync(Guid shopId, CancellationToken ct) => Task.FromResult(Settings);
        public Task AddSettingsAsync(ShopEffiSettings settings, CancellationToken ct) { Settings = settings; return Task.CompletedTask; }
        public Task<List<RepairOrderEffiLine>> ListLinesAsync(Guid shopId, Guid orderId, CancellationToken ct)
            => Task.FromResult(Lines.Where(l => l.RepairOrderId == orderId).ToList());
        public Task<RepairOrderEffiLine?> GetLineAsync(Guid shopId, Guid orderId, Guid lineId, CancellationToken ct)
            => Task.FromResult(Lines.FirstOrDefault(l => l.Id == lineId));
        public Task AddLineAsync(RepairOrderEffiLine line, CancellationToken ct) { Lines.Add(line); return Task.CompletedTask; }
        public void RemoveLine(RepairOrderEffiLine line) => Lines.Remove(line);
        public Task<EffiRemission?> GetRemissionAsync(Guid shopId, Guid orderId, CancellationToken ct) => Task.FromResult(Remission);
        public Task AddRemissionAsync(EffiRemission remission, CancellationToken ct) { Remission = remission; return Task.CompletedTask; }
    }
}
