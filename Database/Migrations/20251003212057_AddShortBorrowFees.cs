using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockSimulator.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddShortBorrowFees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AccruedShortBorrowFees",
                table: "Positions",
                type: "TEXT",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastShortBorrowCalculation",
                table: "Positions",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccruedShortBorrowFees",
                table: "Positions");

            migrationBuilder.DropColumn(
                name: "LastShortBorrowCalculation",
                table: "Positions");
        }
    }
}
