namespace ServerInfraValidator.Models
{
    public class PowerConnection
    {
        public int Id { get; set; }
        public int ConsumerDeviceId { get; set; }        
        public int ProviderDeviceId { get; set; }          
        public required string PsuIdentifier { get; set; }      

        public Device? ConsumerDevice { get; set; }
        public Device? ProviderDevice { get; set; }
    }
}