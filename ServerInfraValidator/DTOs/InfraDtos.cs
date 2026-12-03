using ServerInfraValidator.Models;

namespace ServerInfraValidator.DTOs
{
    // [AI: Gemini] Pomoc przy wygenerowaniu powtarzalnych struktur klas DTO (zweryfikowano i dopasowano do modelu encji).
    public class CreateDatacenterDto
    {
        public required string Name { get; set; }
        public string? Location { get; set; }
        public double RoomWidthM { get; set; } = 6.0;
        public double RoomLengthM { get; set; } = 5.0;
    }

    public class UpdateRoomDimensionsDto
    {
        public double RoomWidthM { get; set; }
        public double RoomLengthM { get; set; }
    }

    public class CreateRackDto
    {
        public int DatacenterId { get; set; }
        public required string Name { get; set; }
        public int CapacityU { get; set; } = 42;
        public int MaxPowerCapacityW { get; set; } = 10000;
        public double MaxWeightKg { get; set; } = 1000;
        public double MaxCoolingCapacityBtu { get; set; } = 35000;
        public double WidthM { get; set; } = 0.6;
        public double DepthM { get; set; } = 1.0;
        public double PosXM { get; set; } = 0.5;
        public double PosYM { get; set; } = 1.0;
        public int RotationDeg { get; set; } = 0;
    }

    public class UpdateRackLayoutDto
    {
        public double WidthM { get; set; }
        public double DepthM { get; set; }
        public double PosXM { get; set; }
        public double PosYM { get; set; }
        public int RotationDeg { get; set; }
    }

    public class DeviceUpsertDto
    {
        public int RackId { get; set; }
        public required string Name { get; set; }
        public DeviceType Type { get; set; }
        public int StartU { get; set; }
        public int HeightInU { get; set; }
        public int PowerDrawW { get; set; }
        public double WeightKg { get; set; }
        public int MaxOutputPowerW { get; set; }
    }

    public class CreatePowerConnectionDto
    {
        public int ConsumerDeviceId { get; set; }
        public int ProviderDeviceId { get; set; }
        public required string PsuIdentifier { get; set; }
    }

    public class CreateNetworkConnectionDto
    {
        public int SourceDeviceId { get; set; }
        public int TargetDeviceId { get; set; }
        public required string PortInfo { get; set; }
    }

    public class CreateDeviceTemplateDto
    {
        public required string Manufacturer { get; set; }
        public required string ModelName { get; set; }
        public DeviceType Type { get; set; }
        public int HeightInU { get; set; }
        public int PowerDrawW { get; set; }
        public double WeightKg { get; set; }
        public int MaxOutputPowerW { get; set; }
        public string? Description { get; set; }
    }

    public class RackMetricsDto
    {
        public int RackId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int DatacenterId { get; set; }
        public int CapacityU { get; set; }
        public int UsedU { get; set; }
        public int UsedPowerW { get; set; }
        public int MaxPowerCapacityW { get; set; }
        public double UsedWeightKg { get; set; }
        public double MaxWeightKg { get; set; }
        public double HeatOutputBtu { get; set; }
        public double MaxCoolingCapacityBtu { get; set; }
        public double WidthM { get; set; }
        public double DepthM { get; set; }
        public double PosXM { get; set; }
        public double PosYM { get; set; }
        public int RotationDeg { get; set; }
        public List<Device> Devices { get; set; } = new();
    }
}