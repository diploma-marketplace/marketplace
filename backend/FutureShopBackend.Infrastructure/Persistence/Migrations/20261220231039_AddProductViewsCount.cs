using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutureShopBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductViewsCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "views_count",
                table: "products",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_views_count_non_negative",
                table: "products",
                sql: "views_count >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_products_views_count_non_negative",
                table: "products");

            migrationBuilder.DropColumn(
                name: "views_count",
                table: "products");
        }
    }
}
