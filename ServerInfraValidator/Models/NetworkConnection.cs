namespace ServerInfraValidator.Models
{
    public class NetworkConnection
    {
        public int Id { get; set; }
        public int SourceDeviceId { get; set; }   
        public int TargetDeviceId { get; set; }   
        public required string PortInfo { get; set; }     

        public Device? SourceDevice { get; set; }
        public Device? TargetDevice { get; set; }
    }
}