using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FutureShopBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformSettingsAndUserAccountStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "account_status",
                table: "AspNetUsers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "active");

            migrationBuilder.CreateTable(
                name: "platform_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    default_user_active_listings_limit = table.Column<int>(type: "integer", nullable: false, defaultValue: 20),
                    verified_fop_active_listings_limit = table.Column<int>(type: "integer", nullable: false, defaultValue: 200),
                    commission_percentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 5.0m),
                    enabled_delivery_methods = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    enabled_payment_methods = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_settings", x => x.id);
                    table.CheckConstraint("ck_platform_settings_commission_range", "commission_percentage >= 0 AND commission_percentage <= 100");
                    table.CheckConstraint("ck_platform_settings_fop_limit_positive", "verified_fop_active_listings_limit > 0");
                    table.CheckConstraint("ck_platform_settings_user_limit_positive", "default_user_active_listings_limit > 0");
                });

            migrationBuilder.InsertData(
                table: "platform_settings",
                columns: new[] { "id", "commission_percentage", "default_user_active_listings_limit", "enabled_delivery_methods", "enabled_payment_methods", "updated_at", "verified_fop_active_listings_limit" },
                values: new object[] { 1, 5.0m, 20, "Courier,PostOffice,Pickup", "TestCard,CashOnDelivery", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 200 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_settings");

            migrationBuilder.DropColumn(
                name: "account_status",
                table: "AspNetUsers");
        }
    }
}
