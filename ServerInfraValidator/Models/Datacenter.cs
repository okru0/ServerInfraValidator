namespace ServerInfraValidator.Models
{
    public class Datacenter
    {
        public int ID { get; set; }
        public required string Name { get; set; }
        public string? Location { get; set; }
        public double RoomWidthM { get; set; } = 6.0;
        public double RoomLengthM { get; set; } = 5.0;

        public List<Rack> Racks { get; set; } = new();
    }
}