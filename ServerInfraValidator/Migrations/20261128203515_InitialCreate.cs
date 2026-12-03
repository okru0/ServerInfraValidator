using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServerInfraValidator.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Datacenters",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Location = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RoomWidthM = table.Column<double>(type: "float", nullable: false),
                    RoomLengthM = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Datacenters", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "DeviceTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Manufacturer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModelName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    HeightInU = table.Column<int>(type: "int", nullable: false),
                    PowerDrawW = table.Column<int>(type: "int", nullable: false),
                    WeightKg = table.Column<double>(type: "float", nullable: false),
                    MaxOutputPowerW = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Racks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DatacenterId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CapacityU = table.Column<int>(type: "int", nullable: false),
                    MaxPowerCapacityW = table.Column<int>(type: "int", nullable: false),
                    MaxWeightKg = table.Column<double>(type: "float", nullable: false),
                    MaxCoolingCapacityBtu = table.Column<double>(type: "float", nullable: false),
                    WidthM = table.Column<double>(type: "float", nullable: false),
                    DepthM = table.Column<double>(type: "float", nullable: false),
                    PosXM = table.Column<double>(type: "float", nullable: false),
                    PosYM = table.Column<double>(type: "float", nullable: false),
                    RotationDeg = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Racks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Racks_Datacenters_DatacenterId",
                        column: x => x.DatacenterId,
                        principalTable: "Datacenters",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RackId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    StartU = table.Column<int>(type: "int", nullable: false),
                    HeightInU = table.Column<int>(type: "int", nullable: false),
                    PowerDrawW = table.Column<int>(type: "int", nullable: false),
                    WeightKg = table.Column<double>(type: "float", nullable: false),
                    MaxOutputPowerW = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Devices_Racks_RackId",
                        column: x => x.RackId,
                        principalTable: "Racks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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
                name: "IX_Devices_RackId",
                table: "Devices",
                column: "RackId");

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

            migrationBuilder.CreateIndex(
                name: "IX_Racks_DatacenterId",
                table: "Racks",
                column: "DatacenterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceTemplates");

            migrationBuilder.DropTable(
                name: "NetworkConnections");

            migrationBuilder.DropTable(
                name: "PowerConnections");

            migrationBuilder.DropTable(
                name: "Devices");

            migrationBuilder.DropTable(
                name: "Racks");

            migrationBuilder.DropTable(
                name: "Datacenters");
        }
    }
}
