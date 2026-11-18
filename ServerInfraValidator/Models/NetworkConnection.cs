namespace ServerInfraValidator.Models
{
    public class NetworkConnection
    {
        public int Id { get; set; }
        public int SourceDeviceId { get; set; } // ID serwera
        public int TargetDeviceId { get; set; } // ID switcha
        public required string PortInfo { get; set; } // np. "eth0" lub "port_12"

        public Device? SourceDevice { get; set; }
        public Device? TargetDevice { get; set; }
    }
}