using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockSimulator.Database.Migrations
{
    /// <inheritdoc />
    public partial class MultiPortfolio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Positions",
                table: "Positions");

            migrationBuilder.AddColumn<Guid>(
                name: "PortfolioId",
                table: "Positions",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "PortfolioId",
                table: "PortfolioSnapshots",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "PortfolioId",
                table: "Orders",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "PortfolioId",
                table: "Executions",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddPrimaryKey(
                name: "PK_Positions",
                table: "Positions",
                columns: new[] { "PortfolioId", "Symbol" });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Portfolios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Portfolios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Portfolios_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Backfill: create a default user and portfolio, and assign existing rows to it
            var defaultUserId = "22222222-2222-2222-2222-222222222222";
            var defaultPortfolioId = "11111111-1111-1111-1111-111111111111";
            migrationBuilder.Sql($@"INSERT INTO Users (Id, Email, CreatedAtUtc)
VALUES ('{defaultUserId}', 'default@local', CURRENT_TIMESTAMP);
INSERT INTO Portfolios (Id, UserId, Name, CreatedAtUtc)
VALUES ('{defaultPortfolioId}', '{defaultUserId}', 'Default', CURRENT_TIMESTAMP);
UPDATE Orders SET PortfolioId = '{defaultPortfolioId}' WHERE PortfolioId = '00000000-0000-0000-0000-000000000000';
UPDATE Executions SET PortfolioId = '{defaultPortfolioId}' WHERE PortfolioId = '00000000-0000-0000-0000-000000000000';
UPDATE PortfolioSnapshots SET PortfolioId = '{defaultPortfolioId}' WHERE PortfolioId = '00000000-0000-0000-0000-000000000000';
UPDATE Positions SET PortfolioId = '{defaultPortfolioId}' WHERE PortfolioId = '00000000-0000-0000-0000-000000000000';
");

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioSnapshots_PortfolioId",
                table: "PortfolioSnapshots",
                column: "PortfolioId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_PortfolioId",
                table: "Orders",
                column: "PortfolioId");

            migrationBuilder.CreateIndex(
                name: "IX_Executions_PortfolioId",
                table: "Executions",
                column: "PortfolioId");

            migrationBuilder.CreateIndex(
                name: "IX_Portfolios_UserId",
                table: "Portfolios",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Executions_Portfolios_PortfolioId",
                table: "Executions",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Portfolios_PortfolioId",
                table: "Orders",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PortfolioSnapshots_Portfolios_PortfolioId",
                table: "PortfolioSnapshots",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Positions_Portfolios_PortfolioId",
                table: "Positions",
                column: "PortfolioId",
                principalTable: "Portfolios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Executions_Portfolios_PortfolioId",
                table: "Executions");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Portfolios_PortfolioId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_PortfolioSnapshots_Portfolios_PortfolioId",
                table: "PortfolioSnapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_Positions_Portfolios_PortfolioId",
                table: "Positions");

            migrationBuilder.DropTable(
                name: "Portfolios");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Positions",
                table: "Positions");

            migrationBuilder.DropIndex(
                name: "IX_PortfolioSnapshots_PortfolioId",
                table: "PortfolioSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_Orders_PortfolioId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Executions_PortfolioId",
                table: "Executions");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "Positions");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "PortfolioSnapshots");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PortfolioId",
                table: "Executions");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Positions",
                table: "Positions",
                column: "Symbol");
        }
    }
}
