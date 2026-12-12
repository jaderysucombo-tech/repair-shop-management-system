using Microsoft.EntityFrameworkCore;
using RepairShop.Application.Abstractions;
using RepairShop.Domain.Effi;
using RepairShop.Infrastructure.Persistence;

namespace RepairShop.Infrastructure.Repositories;

public sealed class EffiStore : IEffiStore
{
    private readonly RepairShopDbContext _db;
    public EffiStore(RepairShopDbContext db) => _db = db;

    public Task<ShopEffiSettings?> GetSettingsAsync(Guid shopId, CancellationToken ct)
        => _db.ShopEffiSettings.FirstOrDefaultAsync(x => x.ShopId == shopId, ct);

    public Task AddSettingsAsync(ShopEffiSettings settings, CancellationToken ct)
        => _db.ShopEffiSettings.AddAsync(settings, ct).AsTask();

    public Task<List<RepairOrderEffiLine>> ListLinesAsync(Guid shopId, Guid orderId, CancellationToken ct)
        => _db.RepairOrderEffiLines
            .Where(x => x.ShopId == shopId && x.RepairOrderId == orderId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<RepairOrderEffiLine?> GetLineAsync(Guid shopId, Guid orderId, Guid lineId, CancellationToken ct)
        => _db.RepairOrderEffiLines.FirstOrDefaultAsync(x => x.ShopId == shopId && x.RepairOrderId == orderId && x.Id == lineId, ct);

    public Task AddLineAsync(RepairOrderEffiLine line, CancellationToken ct)
        => _db.RepairOrderEffiLines.AddAsync(line, ct).AsTask();

    public void RemoveLine(RepairOrderEffiLine line) => _db.RepairOrderEffiLines.Remove(line);

    public Task<EffiRemission?> GetRemissionAsync(Guid shopId, Guid orderId, CancellationToken ct)
        => _db.EffiRemissions.FirstOrDefaultAsync(x => x.ShopId == shopId && x.RepairOrderId == orderId, ct);

    public Task AddRemissionAsync(EffiRemission remission, CancellationToken ct)
        => _db.EffiRemissions.AddAsync(remission, ct).AsTask();
}
