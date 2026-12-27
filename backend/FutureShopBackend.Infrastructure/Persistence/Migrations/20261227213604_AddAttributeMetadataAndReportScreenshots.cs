using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutureShopBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAttributeMetadataAndReportScreenshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "screenshot_urls",
                table: "reports",
                type: "text",
                nullable: false,
                defaultValueSql: "'[]'");

            migrationBuilder.AddColumn<string>(
                name: "allowed_values",
                table: "attributes",
                type: "text",
                nullable: false,
                defaultValueSql: "'[]'");

            migrationBuilder.AddColumn<string>(
                name: "data_type",
                table: "attributes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "text");

            migrationBuilder.AddColumn<bool>(
                name: "is_comparable",
                table: "attributes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_filterable",
                table: "attributes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_required",
                table: "attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "unit",
                table: "attributes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "screenshot_urls",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "allowed_values",
                table: "attributes");

            migrationBuilder.DropColumn(
                name: "data_type",
                table: "attributes");

            migrationBuilder.DropColumn(
                name: "is_comparable",
                table: "attributes");

            migrationBuilder.DropColumn(
                name: "is_filterable",
                table: "attributes");

            migrationBuilder.DropColumn(
                name: "is_required",
                table: "attributes");

            migrationBuilder.DropColumn(
                name: "unit",
                table: "attributes");
        }
    }
}
