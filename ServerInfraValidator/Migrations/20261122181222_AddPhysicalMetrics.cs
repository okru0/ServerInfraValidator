using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServerInfraValidator.Migrations
{
    /// <inheritdoc />
    public partial class AddPhysicalMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "MaxCoolingCapacityBtu",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "MaxWeightKg",
                table: "Racks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "MaxOutputPowerW",
                table: "Devices",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "WeightKg",
                table: "Devices",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxCoolingCapacityBtu",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "MaxWeightKg",
                table: "Racks");

            migrationBuilder.DropColumn(
                name: "MaxOutputPowerW",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "WeightKg",
                table: "Devices");
        }
    }
}
