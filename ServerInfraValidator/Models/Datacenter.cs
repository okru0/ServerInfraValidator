namespace ServerInfraValidator.Models
{
    public class Datacenter
    {
        public int ID {  get; set; }
        public required string Name { get; set; }
        public string? Location { get; set; }
        public List<Rack> Racks { get; set; } = new();
    }
}
