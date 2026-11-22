using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;
using ServerInfraValidator.Services;
using Xunit;

namespace ServerInfraValidator.Tests
{
    public class SpofAnalysisServiceTests
    {
        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        private static async Task<Rack> CreateRackAsync(AppDbContext context)
        {
            var dc = new Datacenter { Name = "DC-SPOF", Location = "Wrocław" };
            context.Datacenters.Add(dc);
            await context.SaveChangesAsync();

            var rack = new Rack { DatacenterId = dc.ID, Name = "Rack-SPOF" };
            context.Racks.Add(rack);
            await context.SaveChangesAsync();
            return rack;
        }

        [Fact]
        public async Task AnalyzeRack_Full2NRedundancy_ReturnsHealthyWithZeroWarnings()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            var ups1 = new Device { RackId = rack.Id, Name = "UPS-1", Type = DeviceType.UPS, StartU = 1, HeightInU = 3, MaxOutputPowerW = 5000 };
            var ups2 = new Device { RackId = rack.Id, Name = "UPS-2", Type = DeviceType.UPS, StartU = 4, HeightInU = 3, MaxOutputPowerW = 5000 };
            var pdu1 = new Device { RackId = rack.Id, Name = "PDU-1", Type = DeviceType.PDU, StartU = 7, HeightInU = 1, MaxOutputPowerW = 3600 };
            var pdu2 = new Device { RackId = rack.Id, Name = "PDU-2", Type = DeviceType.PDU, StartU = 8, HeightInU = 1, MaxOutputPowerW = 3600 };
            var sw1 = new Device { RackId = rack.Id, Name = "SW-1", Type = DeviceType.Switch, StartU = 41, HeightInU = 1, PowerDrawW = 150 };
            var sw2 = new Device { RackId = rack.Id, Name = "SW-2", Type = DeviceType.Switch, StartU = 42, HeightInU = 1, PowerDrawW = 150 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-01", Type = DeviceType.Server, StartU = 15, HeightInU = 2, PowerDrawW = 800 };

            context.Devices.AddRange(ups1, ups2, pdu1, pdu2, sw1, sw2, srv);
            await context.SaveChangesAsync();

            context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = pdu1.Id, ProviderDeviceId = ups1.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = pdu2.Id, ProviderDeviceId = ups2.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pdu1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pdu2.Id, PsuIdentifier = "PSU-2" }
            );
            context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = sw1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = sw2.Id, PortInfo = "eth1" }
            );
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeRackAsync(rack.Id);

            Assert.NotNull(report);
            Assert.True(report.IsHealthy);
            Assert.Equal(1, report.TotalServersChecked);
            Assert.Equal(0, report.ServersWithSpof);
            Assert.Empty(report.PowerLoadWarnings);
            Assert.Empty(report.SpofPowerNodeIds);
            Assert.Empty(report.SpofNetworkNodeIds);
        }

        [Fact]
        public async Task AnalyzeDevice_SinglePowerAndSingleNetwork_ReportsCriticalSpofs()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            var pdu = new Device { RackId = rack.Id, Name = "PDU-1", Type = DeviceType.PDU, StartU = 1, HeightInU = 1, MaxOutputPowerW = 3600 };
            var sw = new Device { RackId = rack.Id, Name = "SW-1", Type = DeviceType.Switch, StartU = 42, HeightInU = 1 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-Single", Type = DeviceType.Server, StartU = 10, HeightInU = 2, PowerDrawW = 500 };

            context.Devices.AddRange(pdu, sw, srv);
            await context.SaveChangesAsync();

            context.PowerConnections.Add(new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pdu.Id, PsuIdentifier = "PSU-1" });
            context.NetworkConnections.Add(new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = sw.Id, PortInfo = "eth0" });
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeDeviceAsync(srv.Id);

            Assert.NotNull(report);
            Assert.False(report.IsRedundant);
            Assert.Contains(report.Warnings, w => w.Contains("KRYTYCZNY SPOF (ZASILANIE)"));
            Assert.Contains(report.Warnings, w => w.Contains("KRYTYCZNY SPOF (SIEĆ)"));
        }

        [Fact]
        public async Task AnalyzeDevice_HiddenUpstreamSpofOnSharedUps_DetectsUpsAsSpof()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            // Dwa osobne PDU, ale oba podpięte do jednego wspólnego UPS-a
            var sharedUps = new Device { RackId = rack.Id, Name = "UPS-Wspolny", Type = DeviceType.UPS, StartU = 1, HeightInU = 3, MaxOutputPowerW = 5000 };
            var pduA = new Device { RackId = rack.Id, Name = "PDU-A", Type = DeviceType.PDU, StartU = 5, HeightInU = 1, MaxOutputPowerW = 3600 };
            var pduB = new Device { RackId = rack.Id, Name = "PDU-B", Type = DeviceType.PDU, StartU = 6, HeightInU = 1, MaxOutputPowerW = 3600 };
            var sw1 = new Device { RackId = rack.Id, Name = "SW-1", Type = DeviceType.Switch, StartU = 41, HeightInU = 1 };
            var sw2 = new Device { RackId = rack.Id, Name = "SW-2", Type = DeviceType.Switch, StartU = 42, HeightInU = 1 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-Hidden", Type = DeviceType.Server, StartU = 15, HeightInU = 2, PowerDrawW = 600 };

            context.Devices.AddRange(sharedUps, pduA, pduB, sw1, sw2, srv);
            await context.SaveChangesAsync();

            context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = pduA.Id, ProviderDeviceId = sharedUps.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = pduB.Id, ProviderDeviceId = sharedUps.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pduA.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pduB.Id, PsuIdentifier = "PSU-2" }
            );
            context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = sw1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = sw2.Id, PortInfo = "eth1" }
            );
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeDeviceAsync(srv.Id);

            Assert.NotNull(report);
            Assert.False(report.IsRedundant);
            Assert.Contains(sharedUps.Id, report.SpofPowerNodeIds);
            Assert.DoesNotContain(pduA.Id, report.SpofPowerNodeIds);
            Assert.DoesNotContain(pduB.Id, report.SpofPowerNodeIds);
        }

        [Fact]
        public async Task AnalyzeDevice_TwoNicsConnectedToSameSwitch_DetectsSwitchAsNetworkSpof()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            var pdu1 = new Device { RackId = rack.Id, Name = "PDU-1", Type = DeviceType.PDU, StartU = 1, HeightInU = 1, MaxOutputPowerW = 3600 };
            var pdu2 = new Device { RackId = rack.Id, Name = "PDU-2", Type = DeviceType.PDU, StartU = 2, HeightInU = 1, MaxOutputPowerW = 3600 };
            var singleSw = new Device { RackId = rack.Id, Name = "SW-Jedyny", Type = DeviceType.Switch, StartU = 42, HeightInU = 1 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-NetSpof", Type = DeviceType.Server, StartU = 10, HeightInU = 2, PowerDrawW = 500 };

            context.Devices.AddRange(pdu1, pdu2, singleSw, srv);
            await context.SaveChangesAsync();

            context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pdu1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pdu2.Id, PsuIdentifier = "PSU-2" }
            );
            // 2 karty sieciowe, ale obie wpięte do tego samego switcha
            context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = singleSw.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srv.Id, TargetDeviceId = singleSw.Id, PortInfo = "eth1" }
            );
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeDeviceAsync(srv.Id);

            Assert.NotNull(report);
            Assert.False(report.IsRedundant);
            Assert.Contains(singleSw.Id, report.SpofNetworkNodeIds);
        }

        [Fact]
        public async Task AnalyzeDevice_CycleInPowerGraph_DetectsTopologyLoopWithoutHanging()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            var pduA = new Device { RackId = rack.Id, Name = "PDU-A", Type = DeviceType.PDU, StartU = 1, HeightInU = 1, MaxOutputPowerW = 3600 };
            var pduB = new Device { RackId = rack.Id, Name = "PDU-B", Type = DeviceType.PDU, StartU = 2, HeightInU = 1, MaxOutputPowerW = 3600 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-Loop", Type = DeviceType.Server, StartU = 10, HeightInU = 2, PowerDrawW = 500 };

            context.Devices.AddRange(pduA, pduB, srv);
            await context.SaveChangesAsync();

            // Pętla zasilania: PDU-A -> PDU-B -> PDU-A (brak źródła root)
            context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = pduA.Id, ProviderDeviceId = pduB.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = pduB.Id, ProviderDeviceId = pduA.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pduA.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv.Id, ProviderDeviceId = pduB.Id, PsuIdentifier = "PSU-2" }
            );
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeDeviceAsync(srv.Id);

            Assert.NotNull(report);
            Assert.Contains(report.Warnings, w => w.Contains("BŁĄD TOPOLOGII"));
        }

        [Fact]
        public async Task AnalyzeRack_NMinus1PowerOverload_DetectsFailoverOverloadWhileNormalIsSafe()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            // Każde PDU wytrzymuje 1500W. Łączny pobór serwerów = 2000W (po 1000W normalnie, 2000W w N-1).
            var pdu1 = new Device { RackId = rack.Id, Name = "PDU-1500A", Type = DeviceType.PDU, StartU = 1, HeightInU = 1, MaxOutputPowerW = 1500 };
            var pdu2 = new Device { RackId = rack.Id, Name = "PDU-1500B", Type = DeviceType.PDU, StartU = 2, HeightInU = 1, MaxOutputPowerW = 1500 };
            var sw1 = new Device { RackId = rack.Id, Name = "SW-1", Type = DeviceType.Switch, StartU = 41, HeightInU = 1 };
            var sw2 = new Device { RackId = rack.Id, Name = "SW-2", Type = DeviceType.Switch, StartU = 42, HeightInU = 1 };
            var srv1 = new Device { RackId = rack.Id, Name = "SRV-1", Type = DeviceType.Server, StartU = 10, HeightInU = 2, PowerDrawW = 900 };
            var srv2 = new Device { RackId = rack.Id, Name = "SRV-2", Type = DeviceType.Server, StartU = 13, HeightInU = 2, PowerDrawW = 1100 };

            context.Devices.AddRange(pdu1, pdu2, sw1, sw2, srv1, srv2);
            await context.SaveChangesAsync();

            context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = srv1.Id, ProviderDeviceId = pdu1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv1.Id, ProviderDeviceId = pdu2.Id, PsuIdentifier = "PSU-2" },
                new PowerConnection { ConsumerDeviceId = srv2.Id, ProviderDeviceId = pdu1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srv2.Id, ProviderDeviceId = pdu2.Id, PsuIdentifier = "PSU-2" }
            );
            context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srv1.Id, TargetDeviceId = sw1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srv1.Id, TargetDeviceId = sw2.Id, PortInfo = "eth1" },
                new NetworkConnection { SourceDeviceId = srv2.Id, TargetDeviceId = sw1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srv2.Id, TargetDeviceId = sw2.Id, PortInfo = "eth1" }
            );
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeRackAsync(rack.Id);

            Assert.NotNull(report);
            Assert.False(report.IsHealthy);
            Assert.Equal(0, report.ServersWithSpof); // Topologicznie 2N jest OK
            Assert.Equal(1000, report.NormalPowerLoadsW[pdu1.Id]);
            Assert.Equal(2000, report.FailoverPowerLoadsW[pdu1.Id]);
            Assert.Contains(pdu1.Id, report.OverloadedPowerNodeIds);
            Assert.Contains(pdu2.Id, report.OverloadedPowerNodeIds);
            Assert.Contains(report.PowerLoadWarnings, w => w.Contains("PRZECIĄŻENIE AWARYJNE (N-1)"));
        }

        [Fact]
        public async Task AnalyzeRack_NormalStatePowerOverload_ReportsNormalOverloadWarning()
        {
            using var context = CreateInMemoryContext();
            var rack = await CreateRackAsync(context);

            var pdu = new Device { RackId = rack.Id, Name = "PDU-Slabe", Type = DeviceType.PDU, StartU = 1, HeightInU = 1, MaxOutputPowerW = 1000 };
            var srv = new Device { RackId = rack.Id, Name = "SRV-Mocny", Type = DeviceType.Server, StartU = 10, HeightInU = 2, PowerDrawW = 1400 };

            context.Devices.AddRange(pdu, srv);
            await context.SaveChangesAsync();

            context.PowerConnections.Add(new PowerConnection
            {
                ConsumerDeviceId = srv.Id,
                ProviderDeviceId = pdu.Id,
                PsuIdentifier = "PSU-1"
            });
            await context.SaveChangesAsync();

            var service = new SpofAnalysisService(context);
            var report = await service.AnalyzeRackAsync(rack.Id);

            Assert.NotNull(report);
            Assert.False(report.IsHealthy);
            Assert.Contains(pdu.Id, report.OverloadedPowerNodeIds);
            Assert.Contains(report.PowerLoadWarnings, w => w.Contains("PRZECIĄŻENIE (STAN NORMALNY)"));
        }
    }
}