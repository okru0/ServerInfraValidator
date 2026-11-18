namespace ServerInfraValidator.Models
{
    public class PowerConnection
    {
        public int Id { get; set; }
        public int ConsumerDeviceId { get; set; } // ID urządzenia, które pobiera prąd (np. Serwer)
        public int ProviderDeviceId { get; set; } // ID urządzenia, które daje prąd (np. listwa PDU, UPS)
        public required string PsuIdentifier { get; set; } // np. "Zasilacz 1", "Zasilacz 2"

        public Device? ConsumerDevice { get; set; }
        public Device? ProviderDevice { get; set; }
    }
}