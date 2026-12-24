using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicalCenter.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSlotIsBooked : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Slots_StartUtc",
                table: "Slots");

            migrationBuilder.DropColumn(
                name: "IsBooked",
                table: "Slots");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsBooked",
                table: "Slots",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Slots_StartUtc",
                table: "Slots",
                column: "StartUtc",
                filter: "\"IsBooked\" = 0");
        }
    }
}
