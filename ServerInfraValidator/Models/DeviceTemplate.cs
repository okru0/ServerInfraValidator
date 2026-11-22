namespace ServerInfraValidator.Models
{
    public class DeviceTemplate
    {
        public int Id { get; set; }
        public required string Manufacturer { get; set; }
        public required string ModelName { get; set; }
        public DeviceType Type { get; set; }
        public int HeightInU { get; set; }
        public int PowerDrawW { get; set; }
        public double WeightKg { get; set; }
        public int MaxOutputPowerW { get; set; }
        public string? Description { get; set; }
    }
}