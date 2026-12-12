using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepairShop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EffiIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TimeZone",
                table: "shops",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "America/Bogota",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldDefaultValue: "America/Argentina/Buenos_Aires");

            migrationBuilder.AlterColumn<string>(
                name: "ReportingCurrency",
                table: "shops",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "COP",
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldDefaultValue: "ARS");

            migrationBuilder.AlterColumn<string>(
                name: "PhoneCountryCode",
                table: "shops",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "57",
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4,
                oldDefaultValue: "54");

            migrationBuilder.AlterColumn<string>(
                name: "DefaultCurrency",
                table: "shops",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "COP",
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldDefaultValue: "ARS");

            migrationBuilder.AddColumn<int>(
                name: "EffiClientCode",
                table: "customers",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "effi_remissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    EffiSucursal = table.Column<int>(type: "integer", nullable: true),
                    EffiRemissionId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Total = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_effi_remissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_effi_remissions_repair_orders_RepairOrderId",
                        column: x => x.RepairOrderId,
                        principalTable: "repair_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_effi_remissions_shops_ShopId",
                        column: x => x.ShopId,
                        principalTable: "shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "repair_order_effi_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    RepairOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EffiArticleId = table.Column<int>(type: "integer", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TaxIds = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsLabor = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_repair_order_effi_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_repair_order_effi_lines_repair_orders_RepairOrderId",
                        column: x => x.RepairOrderId,
                        principalTable: "repair_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_repair_order_effi_lines_shops_ShopId",
                        column: x => x.ShopId,
                        principalTable: "shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_effi_settings",
                columns: table => new
                {
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Sucursal = table.Column<int>(type: "integer", nullable: false),
                    Bodega = table.Column<int>(type: "integer", nullable: false),
                    CentroCostos = table.Column<int>(type: "integer", nullable: false),
                    TarifaPrecio = table.Column<int>(type: "integer", nullable: true),
                    FormaPago = table.Column<int>(type: "integer", nullable: false),
                    MedioPago = table.Column<int>(type: "integer", nullable: true),
                    CajaSucursal = table.Column<int>(type: "integer", nullable: true),
                    CajaId = table.Column<int>(type: "integer", nullable: true),
                    Vendedor = table.Column<int>(type: "integer", nullable: true),
                    ArticuloManoObra = table.Column<int>(type: "integer", nullable: true),
                    RemissionTrigger = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shop_effi_settings", x => x.ShopId);
                    table.ForeignKey(
                        name: "FK_shop_effi_settings_shops_ShopId",
                        column: x => x.ShopId,
                        principalTable: "shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_effi_remissions_RepairOrderId",
                table: "effi_remissions",
                column: "RepairOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_effi_remissions_ShopId",
                table: "effi_remissions",
                column: "ShopId");

            migrationBuilder.CreateIndex(
                name: "IX_effi_remissions_ShopId_Status",
                table: "effi_remissions",
                columns: new[] { "ShopId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_repair_order_effi_lines_RepairOrderId",
                table: "repair_order_effi_lines",
                column: "RepairOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_order_effi_lines_ShopId",
                table: "repair_order_effi_lines",
                column: "ShopId");

            migrationBuilder.CreateIndex(
                name: "IX_repair_order_effi_lines_ShopId_RepairOrderId",
                table: "repair_order_effi_lines",
                columns: new[] { "ShopId", "RepairOrderId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "effi_remissions");

            migrationBuilder.DropTable(
                name: "repair_order_effi_lines");

            migrationBuilder.DropTable(
                name: "shop_effi_settings");

            migrationBuilder.DropColumn(
                name: "EffiClientCode",
                table: "customers");

            migrationBuilder.AlterColumn<string>(
                name: "TimeZone",
                table: "shops",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "America/Argentina/Buenos_Aires",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldDefaultValue: "America/Bogota");

            migrationBuilder.AlterColumn<string>(
                name: "ReportingCurrency",
                table: "shops",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "ARS",
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldDefaultValue: "COP");

            migrationBuilder.AlterColumn<string>(
                name: "PhoneCountryCode",
                table: "shops",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "54",
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4,
                oldDefaultValue: "57");

            migrationBuilder.AlterColumn<string>(
                name: "DefaultCurrency",
                table: "shops",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "ARS",
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldDefaultValue: "COP");
        }
    }
}
