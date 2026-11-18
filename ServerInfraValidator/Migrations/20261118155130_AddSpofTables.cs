using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServerInfraValidator.Migrations
{
    /// <inheritdoc />
    public partial class AddSpofTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NetworkConnections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SourceDeviceId = table.Column<int>(type: "int", nullable: false),
                    TargetDeviceId = table.Column<int>(type: "int", nullable: false),
                    PortInfo = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NetworkConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NetworkConnections_Devices_SourceDeviceId",
                        column: x => x.SourceDeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NetworkConnections_Devices_TargetDeviceId",
                        column: x => x.TargetDeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PowerConnections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConsumerDeviceId = table.Column<int>(type: "int", nullable: false),
                    ProviderDeviceId = table.Column<int>(type: "int", nullable: false),
                    PsuIdentifier = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PowerConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PowerConnections_Devices_ConsumerDeviceId",
                        column: x => x.ConsumerDeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PowerConnections_Devices_ProviderDeviceId",
                        column: x => x.ProviderDeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NetworkConnections_SourceDeviceId",
                table: "NetworkConnections",
                column: "SourceDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_NetworkConnections_TargetDeviceId",
                table: "NetworkConnections",
                column: "TargetDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_PowerConnections_ConsumerDeviceId",
                table: "PowerConnections",
                column: "ConsumerDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_PowerConnections_ProviderDeviceId",
                table: "PowerConnections",
                column: "ProviderDeviceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NetworkConnections");

            migrationBuilder.DropTable(
                name: "PowerConnections");
        }
    }
}
