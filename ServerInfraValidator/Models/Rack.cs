namespace ServerInfraValidator.Models
{
    public class Rack
    {
        public int Id { get; set; }
        public int DatacenterId { get; set; }
        public required string Name { get; set; }
        public int CapacityU { get; set; } = 42;
        public int MaxPowerCapacityW { get; set; }

        public Datacenter? Datacenter { get; set; }
        public List<Device> Devices { get; set; } = new();
    }
}