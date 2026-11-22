using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServerInfraValidator.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomFloorPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "DepthM",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "PosXM",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "PosYM",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "RotationDeg",
                table: "Racks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "WidthM",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "RoomLengthM",
                table: "Datacenters",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "RoomWidthM",
                table: "Datacenters",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DepthM",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "PosXM",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "PosYM",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "RotationDeg",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "WidthM",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "RoomLengthM",
                table: "Datacenters");

            migrationBuilder.DropColumn(
                name: "RoomWidthM",
                table: "Datacenters");
        }
    }
}
