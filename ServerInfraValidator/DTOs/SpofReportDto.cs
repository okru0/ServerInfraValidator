namespace ServerInfraValidator.DTOs
{
    public class DeviceSpofReport
    {
        public int DeviceId { get; set; }
        public string DeviceName { get; set; } = string.Empty;
        public bool IsRedundant => !Warnings.Any();
        public List<string> Warnings { get; set; } = new();
        public List<int> SpofPowerNodeIds { get; set; } = new();
        public List<int> SpofNetworkNodeIds { get; set; } = new();
    }

    public class RackSpofReport
    {
        public int RackId { get; set; }
        public string RackName { get; set; } = string.Empty;
        public int TotalServersChecked { get; set; }
        public int ServersWithSpof => DeviceReports.Count(r => !r.IsRedundant);
        public List<string> PowerLoadWarnings { get; set; } = new();
        public bool IsHealthy => ServersWithSpof == 0 && !PowerLoadWarnings.Any();
        public List<DeviceSpofReport> DeviceReports { get; set; } = new();

        public List<int> SpofPowerNodeIds { get; set; } = new();
        public List<int> SpofNetworkNodeIds { get; set; } = new();
        public List<int> OverloadedPowerNodeIds { get; set; } = new();
        public Dictionary<int, double> NormalPowerLoadsW { get; set; } = new();
        public Dictionary<int, double> FailoverPowerLoadsW { get; set; } = new();
    }
}