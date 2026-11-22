namespace ServerInfraValidator.Models
{
    public class Rack
    {
        public int Id { get; set; }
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

        public Datacenter? Datacenter { get; set; }
        public List<Device> Devices { get; set; } = new();
    }
}