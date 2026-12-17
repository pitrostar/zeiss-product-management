using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProductManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateSequence<int>(
                name: "ProductIdSequence",
                schema: "dbo",
                startValue: 100000L,
                minValue: 100000L,
                maxValue: 999999L);

            migrationBuilder.CreateTable(
                name: "Products",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false, defaultValueSql: "NEXT VALUE FOR dbo.ProductIdSequence"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Stock = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_Id", "[Id] BETWEEN 100000 AND 999999");
                    table.CheckConstraint("CK_Products_Price", "[Price] >= 0");
                    table.CheckConstraint("CK_Products_Stock", "[Stock] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Products_Stock",
                schema: "dbo",
                table: "Products",
                column: "Stock");

            // Development and assessment fixtures. Let the same default allocate every ID.
            migrationBuilder.Sql("""
                INSERT INTO [dbo].[Products] ([Name], [Description], [Price], [Stock], [CreatedAtUtc])
                VALUES
                    (N'Precision Optical Lens', N'Coated lens for a bench prototype.', 249.99, 25, '2026-01-01T00:00:00+00:00'),
                    (N'Industrial Microscope', N'Inspection station with a tilting stage.', 1499.00, 8, '2026-01-01T00:00:00+00:00'),
                    (N'Digital Imaging Sensor', N'Compact sensor for a demo rig.', 399.50, 15, '2026-01-01T00:00:00+00:00'),
                    (N'Optical Calibration Kit', N'Grid targets and alignment cards.', 189.00, 12, '2026-01-01T00:00:00+00:00'),
                    (N'Protective Lens Filter', N'Clear threaded filter for field work.', 49.99, 100, '2026-01-01T00:00:00+00:00'),
                    (N'Inspection Camera', N'Bench camera with adjustable focus.', 899.00, 5, '2026-01-01T00:00:00+00:00'),
                    (N'Laboratory Objective Lens', N'High magnification training objective.', 599.00, 0, '2026-01-01T00:00:00+00:00'),
                    (N'Optical Cleaning Kit', N'Blower, cloth and soft brush.', 24.99, 150, '2026-01-01T00:00:00+00:00');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Products",
                schema: "dbo");

            migrationBuilder.DropSequence(
                name: "ProductIdSequence",
                schema: "dbo");
        }
    }
}
