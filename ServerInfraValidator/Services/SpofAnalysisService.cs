using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Services
{
    public class SpofAnalysisService
    {
        private readonly AppDbContext _context;

        public SpofAnalysisService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<DeviceSpofReport?> AnalyzeDeviceAsync(int deviceId)
        {
            var device = await _context.Devices.FindAsync(deviceId);
            if (device == null) return null;

            var report = new DeviceSpofReport
            {
                DeviceId = device.Id,
                DeviceName = device.Name
            };

            if (device.Type != DeviceType.Server)
            {
                return report;
            }

            var allDevices = await _context.Devices.ToDictionaryAsync(d => d.Id);
            var allPowerConnections = await _context.PowerConnections.ToListAsync();
            var allNetworkConnections = await _context.NetworkConnections.ToListAsync();

            // 1. Sprawdzenie minimalnej liczby fizycznych przyłączy (PSU i NIC)
            if (allPowerConnections.Count(p => p.ConsumerDeviceId == deviceId) < 2)
            {
                report.Warnings.Add("KRYTYCZNY SPOF (ZASILANIE): Serwer ma mniej niż 2 kable/zasilacze (PSU).");
            }

            if (allNetworkConnections.Count(n => n.SourceDeviceId == deviceId) < 2)
            {
                report.Warnings.Add("KRYTYCZNY SPOF (SIEĆ): Serwer ma mniej niż 2 połączenia sieciowe (NIC).");
            }

            // 2. Wielopoziomowa symulacja awarii N-1 dla obu warstw
            var powerGraph = allPowerConnections.ToLookup(c => c.ConsumerDeviceId, c => c.ProviderDeviceId);
            var networkGraph = allNetworkConnections.ToLookup(c => c.SourceDeviceId, c => c.TargetDeviceId);

            AnalyzeChainSpof(deviceId, "ZASILANIE", powerGraph, allDevices, report.Warnings);
            AnalyzeChainSpof(deviceId, "SIEĆ", networkGraph, allDevices, report.Warnings);

            return report;
        }

        public async Task<RackSpofReport?> AnalyzeRackAsync(int rackId)
        {
            var rack = await _context.Racks
                .Include(r => r.Devices)
                .FirstOrDefaultAsync(r => r.Id == rackId);

            if (rack == null) return null;

            var servers = rack.Devices.Where(d => d.Type == DeviceType.Server).ToList();
            var rackReport = new RackSpofReport
            {
                RackId = rack.Id,
                RackName = rack.Name,
                TotalServersChecked = servers.Count
            };

            foreach (var server in servers)
            {
                var deviceReport = await AnalyzeDeviceAsync(server.Id);
                if (deviceReport != null)
                {
                    rackReport.DeviceReports.Add(deviceReport);
                }
            }

            return rackReport;
        }

        private void AnalyzeChainSpof(
            int deviceId,
            string layerName,
            ILookup<int, int> graph,
            Dictionary<int, Device> allDevices,
            List<string> warnings)
        {
            var upstreamNodes = GetReachableUpstreamNodes(deviceId, graph);
            var rootSources = upstreamNodes
                .Where(nodeId => !graph[nodeId].Any())
                .ToHashSet();

            if (upstreamNodes.Any() && !rootSources.Any())
            {
                warnings.Add($"BŁĄD TOPOLOGII ({layerName}): Wykryto pętlę w połączeniach (brak urządzenia źródłowego).");
                return;
            }

            foreach (var nodeId in upstreamNodes)
            {
                bool stillConnected = CanReachAnyRoot(deviceId, nodeId, rootSources, graph);
                if (!stillConnected)
                {
                    var spofDevice = allDevices[nodeId];
                    warnings.Add($"SPOF ({layerName}): Awaria urządzenia '{spofDevice.Name}' ({spofDevice.Type}, ID: {spofDevice.Id}) całkowicie odcina serwer.");
                }
            }
        }

        private HashSet<int> GetReachableUpstreamNodes(int startDeviceId, ILookup<int, int> graph)
        {
            var upstream = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(startDeviceId);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (var nextId in graph[current])
                {
                    if (nextId != startDeviceId && upstream.Add(nextId))
                    {
                        queue.Enqueue(nextId);
                    }
                }
            }

            return upstream;
        }

        private bool CanReachAnyRoot(int startDeviceId, int excludedDeviceId, HashSet<int> rootSources, ILookup<int, int> graph)
        {
            var visited = new HashSet<int> { startDeviceId, excludedDeviceId };
            var queue = new Queue<int>();
            queue.Enqueue(startDeviceId);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (var nextId in graph[current])
                {
                    if (visited.Contains(nextId)) continue;
                    if (rootSources.Contains(nextId)) return true;

                    visited.Add(nextId);
                    queue.Enqueue(nextId);
                }
            }

            return false;
        }
    }
}