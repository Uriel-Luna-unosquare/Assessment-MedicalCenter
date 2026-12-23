using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicalCenter.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCancelledAppointments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CancelledAppointments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AppointmentId = table.Column<int>(type: "INTEGER", nullable: false),
                    SlotId = table.Column<int>(type: "INTEGER", nullable: false),
                    PatientId = table.Column<int>(type: "INTEGER", nullable: false),
                    BookedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CancelledAppointments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CancelledAppointments_Slots_SlotId",
                        column: x => x.SlotId,
                        principalTable: "Slots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CancelledAppointments_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CancelledAppointments_AppointmentId",
                table: "CancelledAppointments",
                column: "AppointmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CancelledAppointments_PatientId",
                table: "CancelledAppointments",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_CancelledAppointments_SlotId",
                table: "CancelledAppointments",
                column: "SlotId");

            migrationBuilder.Sql(
                "INSERT INTO CancelledAppointments (AppointmentId, SlotId, PatientId, BookedAt, CancelledAt) " +
                "SELECT Id, SlotId, PatientId, BookedAt, CURRENT_TIMESTAMP FROM Appointments WHERE State = 2;");
            migrationBuilder.Sql("DELETE FROM Appointments WHERE State = 2;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "INSERT INTO Appointments (Id, SlotId, PatientId, State, BookedAt) " +
                "SELECT AppointmentId, SlotId, PatientId, 2, BookedAt FROM CancelledAppointments;");
            migrationBuilder.Sql("DELETE FROM CancelledAppointments;");

            migrationBuilder.DropTable(
                name: "CancelledAppointments");
        }
    }
}