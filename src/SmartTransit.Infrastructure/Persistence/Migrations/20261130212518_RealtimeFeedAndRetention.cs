using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTransit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RealtimeFeedAndRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "external_id",
                table: "vehicles",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_vehicles_external_id",
                table: "vehicles",
                column: "external_id",
                unique: true,
                filter: "external_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vehicle_positions_recorded_at",
                table: "vehicle_positions",
                column: "recorded_at")
                .Annotation("Npgsql:IndexMethod", "brin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vehicles_external_id",
                table: "vehicles");

            migrationBuilder.DropIndex(
                name: "ix_vehicle_positions_recorded_at",
                table: "vehicle_positions");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "vehicles");
        }
    }
}
