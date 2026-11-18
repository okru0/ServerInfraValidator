namespace ServerInfraValidator.Models
{
    public class DeviceSpofReport
    {
        public int DeviceId { get; set; }
        public string DeviceName { get; set; } = string.Empty;
        public bool IsRedundant => !Warnings.Any();
        public List<string> Warnings { get; set; } = new();
    }

    public class RackSpofReport
    {
        public int RackId { get; set; }
        public string RackName { get; set; } = string.Empty;
        public int TotalServersChecked { get; set; }
        public int ServersWithSpof => DeviceReports.Count(r => !r.IsRedundant);
        public List<DeviceSpofReport> DeviceReports { get; set; } = new();
    }
}