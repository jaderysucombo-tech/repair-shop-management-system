using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepairShop.Domain.Effi;
using RepairShop.Domain.RepairOrders;
using RepairShop.Domain.Shops;

namespace RepairShop.Infrastructure.Persistence.Configurations;

internal sealed class ShopEffiSettingsConfiguration : IEntityTypeConfiguration<ShopEffiSettings>
{
    public void Configure(EntityTypeBuilder<ShopEffiSettings> b)
    {
        b.ToTable("shop_effi_settings");
        b.HasKey(x => x.ShopId);
        b.HasOne<Shop>().WithOne().HasForeignKey<ShopEffiSettings>(x => x.ShopId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.UpdatedAtUtc).IsRequired();
    }
}

internal sealed class RepairOrderEffiLineConfiguration : IEntityTypeConfiguration<RepairOrderEffiLine>
{
    public void Configure(EntityTypeBuilder<RepairOrderEffiLine> b)
    {
        b.ToTable("repair_order_effi_lines");
        b.HasKey(x => x.Id);
        b.BelongsToShop();
        b.HasOne<RepairOrder>().WithMany().HasForeignKey(x => x.RepairOrderId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.ShopId, x.RepairOrderId });

        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(255).IsRequired();
        b.Property(x => x.Quantity).HasColumnType("numeric(18,4)");
        b.Property(x => x.UnitPrice).HasColumnType(ConfigurationExtensions.MoneyType);
        b.Property(x => x.TaxIds).HasMaxLength(100);
        b.Ignore(x => x.Subtotal);
    }
}

internal sealed class EffiRemissionConfiguration : IEntityTypeConfiguration<EffiRemission>
{
    public void Configure(EntityTypeBuilder<EffiRemission> b)
    {
        b.ToTable("effi_remissions");
        b.HasKey(x => x.Id);
        b.BelongsToShop();
        b.HasRowVersion();
        b.HasOne<RepairOrder>().WithMany().HasForeignKey(x => x.RepairOrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.RepairOrderId).IsUnique();
        b.HasIndex(x => new { x.ShopId, x.Status });

        b.Property(x => x.IdempotencyKey).HasMaxLength(36).IsRequired();
        b.Property(x => x.EffiRemissionId).HasMaxLength(40);
        b.Property(x => x.Total).HasColumnType(ConfigurationExtensions.MoneyType);
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.Ignore(x => x.IsCreated);
    }
}
