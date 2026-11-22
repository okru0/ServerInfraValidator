using Microsoft.AspNetCore.Mvc;
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DemoController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DemoController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("seed")]
        public async Task<IActionResult> SeedDemoInfrastructure()
        {
            // Czyszczenie bazy w kolejności wymaganej przez klucze obce
            _context.PowerConnections.RemoveRange(_context.PowerConnections);
            _context.NetworkConnections.RemoveRange(_context.NetworkConnections);
            _context.Devices.RemoveRange(_context.Devices);
            _context.Racks.RemoveRange(_context.Racks);
            _context.Datacenters.RemoveRange(_context.Datacenters);
            await _context.SaveChangesAsync();

            var dc = new Datacenter { Name = "Serwerownia Demo", Location = "Wrocław", RoomWidthM = 6.0, RoomLengthM = 5.0 };
            _context.Datacenters.Add(dc);
            await _context.SaveChangesAsync();

            var rackA = new Rack
            {
                DatacenterId = dc.ID,
                Name = "Szafa A (Wzorcowa 2N)",
                CapacityU = 42,
                MaxPowerCapacityW = 10000,
                MaxWeightKg = 1000,
                MaxCoolingCapacityBtu = 35000,
                WidthM = 0.6,
                DepthM = 1.0,
                PosXM = 1.8,
                PosYM = 1.8,
                RotationDeg = 0
            };

            var rackB = new Rack
            {
                DatacenterId = dc.ID,
                Name = "Szafa B (Wykryte błędy SPOF i N-1)",
                CapacityU = 42,
                MaxPowerCapacityW = 8000,
                MaxWeightKg = 800,
                MaxCoolingCapacityBtu = 28000,
                WidthM = 0.6,
                DepthM = 1.0,
                PosXM = 2.4,
                PosYM = 1.8,
                RotationDeg = 0
            };

            _context.Racks.AddRange(rackA, rackB);
            await _context.SaveChangesAsync();

            // --- URZĄDZENIA W SZAFIE A (Wzorcowa redundancja 2N) ---
            var upsA1 = new Device { RackId = rackA.Id, Name = "UPS-A1", Type = DeviceType.UPS, StartU = 1, HeightInU = 3, PowerDrawW = 0, WeightKg = 45, MaxOutputPowerW = 5000 };
            var upsA2 = new Device { RackId = rackA.Id, Name = "UPS-A2", Type = DeviceType.UPS, StartU = 4, HeightInU = 3, PowerDrawW = 0, WeightKg = 45, MaxOutputPowerW = 5000 };
            var pduA1 = new Device { RackId = rackA.Id, Name = "PDU-A1", Type = DeviceType.PDU, StartU = 8, HeightInU = 1, PowerDrawW = 0, WeightKg = 5, MaxOutputPowerW = 3600 };
            var pduA2 = new Device { RackId = rackA.Id, Name = "PDU-A2", Type = DeviceType.PDU, StartU = 9, HeightInU = 1, PowerDrawW = 0, WeightKg = 5, MaxOutputPowerW = 3600 };
            var srvA1 = new Device { RackId = rackA.Id, Name = "Dell R750 (DB-01)", Type = DeviceType.Server, StartU = 15, HeightInU = 2, PowerDrawW = 850, WeightKg = 28 };
            var srvA2 = new Device { RackId = rackA.Id, Name = "Dell R750 (APP-01)", Type = DeviceType.Server, StartU = 18, HeightInU = 2, PowerDrawW = 750, WeightKg = 26 };
            var swA1 = new Device { RackId = rackA.Id, Name = "Switch ToR-A1", Type = DeviceType.Switch, StartU = 41, HeightInU = 1, PowerDrawW = 150, WeightKg = 8 };
            var swA2 = new Device { RackId = rackA.Id, Name = "Switch ToR-A2", Type = DeviceType.Switch, StartU = 42, HeightInU = 1, PowerDrawW = 150, WeightKg = 8 };

            // --- URZĄDZENIA W SZAFIE B (Celowe błędy: wspólny UPS + za słabe PDU w N-1 + 1 link sieciowy) ---
            var upsB1 = new Device { RackId = rackB.Id, Name = "UPS-B-Wspolny", Type = DeviceType.UPS, StartU = 1, HeightInU = 3, PowerDrawW = 0, WeightKg = 40, MaxOutputPowerW = 4000 };
            var pduB1 = new Device { RackId = rackB.Id, Name = "PDU-B1 (1500W)", Type = DeviceType.PDU, StartU = 5, HeightInU = 1, PowerDrawW = 0, WeightKg = 4, MaxOutputPowerW = 1500 };
            var pduB2 = new Device { RackId = rackB.Id, Name = "PDU-B2 (1500W)", Type = DeviceType.PDU, StartU = 6, HeightInU = 1, PowerDrawW = 0, WeightKg = 4, MaxOutputPowerW = 1500 };
            var srvB1 = new Device { RackId = rackB.Id, Name = "HPE DL380 (WEB-01)", Type = DeviceType.Server, StartU = 12, HeightInU = 2, PowerDrawW = 900, WeightKg = 25 };
            var srvB2 = new Device { RackId = rackB.Id, Name = "HPE DL380 (GPU-01)", Type = DeviceType.Server, StartU = 15, HeightInU = 2, PowerDrawW = 1100, WeightKg = 32 };
            var swB1 = new Device { RackId = rackB.Id, Name = "Switch-B1", Type = DeviceType.Switch, StartU = 42, HeightInU = 1, PowerDrawW = 120, WeightKg = 7 };

            _context.Devices.AddRange(
                upsA1, upsA2, pduA1, pduA2, srvA1, srvA2, swA1, swA2,
                upsB1, pduB1, pduB2, srvB1, srvB2, swB1
            );
            await _context.SaveChangesAsync();

            // --- POŁĄCZENIA SZAFY A (Pełne 2N) ---
            _context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = pduA1.Id, ProviderDeviceId = upsA1.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = pduA2.Id, ProviderDeviceId = upsA2.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = srvA1.Id, ProviderDeviceId = pduA1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srvA1.Id, ProviderDeviceId = pduA2.Id, PsuIdentifier = "PSU-2" },
                new PowerConnection { ConsumerDeviceId = srvA2.Id, ProviderDeviceId = pduA1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srvA2.Id, ProviderDeviceId = pduA2.Id, PsuIdentifier = "PSU-2" },
                new PowerConnection { ConsumerDeviceId = swA1.Id, ProviderDeviceId = pduA1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = swA2.Id, ProviderDeviceId = pduA2.Id, PsuIdentifier = "PSU-1" }
            );

            _context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srvA1.Id, TargetDeviceId = swA1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srvA1.Id, TargetDeviceId = swA2.Id, PortInfo = "eth1" },
                new NetworkConnection { SourceDeviceId = srvA2.Id, TargetDeviceId = swA1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srvA2.Id, TargetDeviceId = swA2.Id, PortInfo = "eth1" }
            );

            // --- POŁĄCZENIA SZAFY B (Błędy: wspólny UPS + 2000W na PDU 1500W w N-1 + brak drugiego switcha) ---
            _context.PowerConnections.AddRange(
                new PowerConnection { ConsumerDeviceId = pduB1.Id, ProviderDeviceId = upsB1.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = pduB2.Id, ProviderDeviceId = upsB1.Id, PsuIdentifier = "IN-1" },
                new PowerConnection { ConsumerDeviceId = srvB1.Id, ProviderDeviceId = pduB1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srvB1.Id, ProviderDeviceId = pduB2.Id, PsuIdentifier = "PSU-2" },
                new PowerConnection { ConsumerDeviceId = srvB2.Id, ProviderDeviceId = pduB1.Id, PsuIdentifier = "PSU-1" },
                new PowerConnection { ConsumerDeviceId = srvB2.Id, ProviderDeviceId = pduB2.Id, PsuIdentifier = "PSU-2" }
            );

            _context.NetworkConnections.AddRange(
                new NetworkConnection { SourceDeviceId = srvB1.Id, TargetDeviceId = swB1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srvB2.Id, TargetDeviceId = swB1.Id, PortInfo = "eth0" },
                new NetworkConnection { SourceDeviceId = srvB2.Id, TargetDeviceId = swB1.Id, PortInfo = "eth1" }
            );

            await _context.SaveChangesAsync();
            await DeviceTemplatesController.SeedDefaultTemplatesAsync(_context);

            return Ok(new
            {
                Message = "Załadowano przykładową infrastrukturę demo.",
                DatacenterId = dc.ID,
                RackA_Id = rackA.Id,
                RackB_Id = rackB.Id
            });
        }
    }
}