using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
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
                return report;

            var allDevices = await _context.Devices.ToDictionaryAsync(d => d.Id);
            var allPowerConnections = await _context.PowerConnections.ToListAsync();
            var allNetworkConnections = await _context.NetworkConnections.ToListAsync();

            if (allPowerConnections.Count(p => p.ConsumerDeviceId == deviceId) < 2)
                report.Warnings.Add("KRYTYCZNY SPOF (ZASILANIE): Serwer ma mniej niż 2 kable/zasilacze (PSU).");

            if (allNetworkConnections.Count(n => n.SourceDeviceId == deviceId) < 2)
                report.Warnings.Add("KRYTYCZNY SPOF (SIEĆ): Serwer ma mniej niż 2 połączenia sieciowe (NIC).");

            var powerGraph = allPowerConnections.ToLookup(c => c.ConsumerDeviceId, c => c.ProviderDeviceId);
            var networkGraph = allNetworkConnections.ToLookup(c => c.SourceDeviceId, c => c.TargetDeviceId);

            AnalyzeChainSpof(deviceId, "ZASILANIE", powerGraph, allDevices, report.Warnings, report.SpofPowerNodeIds);
            AnalyzeChainSpof(deviceId, "SIEĆ", networkGraph, allDevices, report.Warnings, report.SpofNetworkNodeIds);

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

            var powerSpofSet = new HashSet<int>();
            var netSpofSet = new HashSet<int>();

            foreach (var server in servers)
            {
                var deviceReport = await AnalyzeDeviceAsync(server.Id);
                if (deviceReport != null)
                {
                    rackReport.DeviceReports.Add(deviceReport);
                    foreach (var id in deviceReport.SpofPowerNodeIds) powerSpofSet.Add(id);
                    foreach (var id in deviceReport.SpofNetworkNodeIds) netSpofSet.Add(id);
                }
            }

            rackReport.SpofPowerNodeIds = powerSpofSet.ToList();
            rackReport.SpofNetworkNodeIds = netSpofSet.ToList();

            await AnalyzePowerOverloadNMinus1Async(rack, rackReport);

            return rackReport;
        }

        private async Task AnalyzePowerOverloadNMinus1Async(Rack rack, RackSpofReport rackReport)
        {
            var allDevices = await _context.Devices.ToDictionaryAsync(d => d.Id);
            var allPowerConnections = await _context.PowerConnections.ToListAsync();
            var powerGraph = allPowerConnections.ToLookup(c => c.ConsumerDeviceId, c => c.ProviderDeviceId);

            var relevantPowerNodes = new HashSet<int>();
            foreach (var dev in rack.Devices)
            {
                if (dev.Type == DeviceType.PDU || dev.Type == DeviceType.UPS)
                    relevantPowerNodes.Add(dev.Id);

                foreach (var upId in GetReachableUpstreamNodes(dev.Id, powerGraph))
                    relevantPowerNodes.Add(upId);
            }

            var rootSources = allDevices.Values
                .Where(d => (d.Type == DeviceType.PDU || d.Type == DeviceType.UPS) && !powerGraph[d.Id].Any())
                .Select(d => d.Id)
                .ToHashSet();

            var overloadedSet = new HashSet<int>();
            var maxFailoverLoads = new Dictionary<int, double>();

            var normalLoads = CalculatePowerLoads(allDevices, powerGraph, rootSources, excludedDeviceId: null);
            foreach (var nodeId in relevantPowerNodes)
            {
                var powerDevice = allDevices[nodeId];
                double load = normalLoads.GetValueOrDefault(nodeId);
                rackReport.NormalPowerLoadsW[nodeId] = Math.Round(load, 1);
                maxFailoverLoads[nodeId] = load;

                if (powerDevice.MaxOutputPowerW > 0 && load > powerDevice.MaxOutputPowerW)
                {
                    overloadedSet.Add(nodeId);
                    rackReport.PowerLoadWarnings.Add(
                        $"PRZECIĄŻENIE (STAN NORMALNY): '{powerDevice.Name}' ({powerDevice.Type}) obciążone w {load:F0}W / {powerDevice.MaxOutputPowerW}W.");
                }
            }

            foreach (var failedNodeId in relevantPowerNodes)
            {
                var failedDevice = allDevices[failedNodeId];
                var failoverLoads = CalculatePowerLoads(allDevices, powerGraph, rootSources, excludedDeviceId: failedNodeId);

                foreach (var otherNodeId in relevantPowerNodes.Where(id => id != failedNodeId))
                {
                    var otherDevice = allDevices[otherNodeId];
                    double failoverLoad = failoverLoads.GetValueOrDefault(otherNodeId);
                    double normalLoad = normalLoads.GetValueOrDefault(otherNodeId);

                    if (failoverLoad > maxFailoverLoads[otherNodeId])
                        maxFailoverLoads[otherNodeId] = failoverLoad;

                    if (otherDevice.MaxOutputPowerW > 0 && failoverLoad > otherDevice.MaxOutputPowerW && failoverLoad > normalLoad)
                    {
                        overloadedSet.Add(otherNodeId);
                        rackReport.PowerLoadWarnings.Add(
                            $"PRZECIĄŻENIE AWARYJNE (N-1): Awaria '{failedDevice.Name}' powoduje przeciążenie '{otherDevice.Name}' ({failoverLoad:F0}W / {otherDevice.MaxOutputPowerW}W).");
                    }
                }
            }

            rackReport.OverloadedPowerNodeIds = overloadedSet.ToList();
            rackReport.FailoverPowerLoadsW = maxFailoverLoads.ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value, 1));
        }

        private Dictionary<int, double> CalculatePowerLoads(
            Dictionary<int, Device> allDevices,
            ILookup<int, int> powerGraph,
            HashSet<int> rootSources,
            int? excludedDeviceId)
        {
            var loads = new Dictionary<int, double>();

            var alivePowerNodes = new HashSet<int>();
            foreach (var dev in allDevices.Values.Where(d => d.Type == DeviceType.PDU || d.Type == DeviceType.UPS))
            {
                if (dev.Id == excludedDeviceId) continue;

                bool isAlive = rootSources.Contains(dev.Id) ||
                               (excludedDeviceId == null
                                   ? GetReachableUpstreamNodes(dev.Id, powerGraph).Any(rootSources.Contains)
                                   : CanReachAnyRoot(dev.Id, excludedDeviceId.Value, rootSources, powerGraph));

                if (isAlive) alivePowerNodes.Add(dev.Id);
            }

            foreach (var consumer in allDevices.Values.Where(d => d.PowerDrawW > 0 && d.Id != excludedDeviceId))
            {
                DistributePower(consumer.Id, consumer.PowerDrawW, alivePowerNodes, powerGraph, loads, new HashSet<int> { consumer.Id });
            }

            return loads;
        }

        // [AI: Gemini] Wsparcie przy refaktoryzacji rekurencyjnego rozpływu mocy z kontrolą odwiedzonych węzłów (pathVisited) chroniącą przed cyklami.
        private void DistributePower(
            int currentId,
            double watts,
            HashSet<int> alivePowerNodes,
            ILookup<int, int> powerGraph,
            Dictionary<int, double> loads,
            HashSet<int> pathVisited)
        {
            var activeProviders = powerGraph[currentId]
                .Where(p => alivePowerNodes.Contains(p) && !pathVisited.Contains(p))
                .Distinct()
                .ToList();

            if (activeProviders.Count == 0) return;

            double share = watts / activeProviders.Count;
            foreach (var providerId in activeProviders)
            {
                loads[providerId] = loads.GetValueOrDefault(providerId) + share;
                pathVisited.Add(providerId);
                DistributePower(providerId, share, alivePowerNodes, powerGraph, loads, pathVisited);
                pathVisited.Remove(providerId);
            }
        }

        // [AI: Gemini] Konsultacja dekompozycji algorytmu wykrywania punktów SPOF oraz pętli w grafie skierowanym (BFS).
        private void AnalyzeChainSpof(
            int deviceId,
            string layerName,
            ILookup<int, int> graph,
            Dictionary<int, Device> allDevices,
            List<string> warnings,
            List<int> spofNodeIds)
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
                    if (!spofNodeIds.Contains(nodeId))
                        spofNodeIds.Add(nodeId);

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