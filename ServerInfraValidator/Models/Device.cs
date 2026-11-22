namespace ServerInfraValidator.Models
{
    public enum DeviceType { Server, Switch, PDU, UPS, Router }

    public class Device
    {
        public int Id { get; set; }
        public int RackId { get; set; }
        public required string Name { get; set; }
        public DeviceType Type { get; set; }
        public int StartU { get; set; }
        public int HeightInU { get; set; }
        public int PowerDrawW { get; set; }
        public double WeightKg { get; set; }
        public int MaxOutputPowerW { get; set; }

        public Rack? Rack { get; set; }
    }
}