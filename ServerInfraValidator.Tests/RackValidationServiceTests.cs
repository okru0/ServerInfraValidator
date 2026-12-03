using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
using ServerInfraValidator.Models;
using ServerInfraValidator.Services;
using Xunit;

namespace ServerInfraValidator.Tests
{
    // [AI: Gemini] Pomoc przy opracowaniu szablonów testów xUnit (wzorzec Arrange-Act-Assert) i konfiguracji kontekstu InMemory; przypadki brzegowe zweryfikowane i dostosowane przez autora.
    public class RackValidationServiceTests
    {
        private static AppDbContext CreateInMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        private static async Task<(Datacenter dc, Rack rack)> SeedBasicRackAsync(
            AppDbContext context,
            int capacityU = 42,
            int maxPowerW = 10000,
            double maxWeightKg = 1000,
            double maxCoolingBtu = 35000)
        {
            var dc = new Datacenter
            {
                Name = "DC Testowe",
                Location = "Wrocław",
                RoomWidthM = 6.0,
                RoomLengthM = 5.0
            };
            context.Datacenters.Add(dc);
            await context.SaveChangesAsync();

            var rack = new Rack
            {
                DatacenterId = dc.ID,
                Name = "Rack-01",
                CapacityU = capacityU,
                MaxPowerCapacityW = maxPowerW,
                MaxWeightKg = maxWeightKg,
                MaxCoolingCapacityBtu = maxCoolingBtu,
                WidthM = 0.6,
                DepthM = 1.0,
                PosXM = 1.0,
                PosYM = 1.0,
                RotationDeg = 0
            };
            context.Racks.Add(rack);
            await context.SaveChangesAsync();

            return (dc, rack);
        }

        [Fact]
        public async Task ValidateDevice_ValidPlacement_ReturnsTrue()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context);
            var service = new RackValidationService(context);

            var dto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Dell R750",
                Type = DeviceType.Server,
                StartU = 10,
                HeightInU = 2,
                PowerDrawW = 850,
                WeightKg = 28
            };

            var result = await service.ValidateDevicePlacementAsync(dto);

            Assert.True(result.IsValid);
            Assert.Null(result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDevice_OverlappingU_ReturnsFalseWithCollisionError()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context);
            context.Devices.Add(new Device
            {
                RackId = rack.Id,
                Name = "Istniejący Serwer",
                Type = DeviceType.Server,
                StartU = 10,
                HeightInU = 2,   
                PowerDrawW = 500,
                WeightKg = 20
            });
            await context.SaveChangesAsync();

            var service = new RackValidationService(context);
            var collidingDto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Nowy Serwer",
                Type = DeviceType.Server,
                StartU = 11,    
                HeightInU = 2,
                PowerDrawW = 500,
                WeightKg = 20
            };

            var result = await service.ValidateDevicePlacementAsync(collidingDto);

            Assert.False(result.IsValid);
            Assert.Contains("Kolizja U", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDevice_AdjacentU_ReturnsTrue()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context);
            context.Devices.Add(new Device
            {
                RackId = rack.Id,
                Name = "Serwer 1",
                Type = DeviceType.Server,
                StartU = 10,
                HeightInU = 2,  
                PowerDrawW = 500,
                WeightKg = 20
            });
            await context.SaveChangesAsync();

            var service = new RackValidationService(context);
            var adjacentDto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Serwer 2",
                Type = DeviceType.Server,
                StartU = 12,    
                HeightInU = 2,
                PowerDrawW = 500,
                WeightKg = 20
            };

            var result = await service.ValidateDevicePlacementAsync(adjacentDto);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateDevice_ExceedsRackHeight_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context, capacityU: 42);
            var service = new RackValidationService(context);

            var dto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Za wysoki serwer",
                Type = DeviceType.Server,
                StartU = 41,
                HeightInU = 3,    
                PowerDrawW = 500,
                WeightKg = 20
            };

            var result = await service.ValidateDevicePlacementAsync(dto);

            Assert.False(result.IsValid);
            Assert.Contains("nie mieści się", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDevice_EditSameDeviceShiftedBy1U_ExcludesSelfAndReturnsTrue()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context);
            var existing = new Device
            {
                RackId = rack.Id,
                Name = "Serwer Edytowany",
                Type = DeviceType.Server,
                StartU = 10,
                HeightInU = 2,  
                PowerDrawW = 500,
                WeightKg = 20
            };
            context.Devices.Add(existing);
            await context.SaveChangesAsync();

            var service = new RackValidationService(context);
            var movedDto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Serwer Edytowany",
                Type = DeviceType.Server,
                StartU = 11,        
                HeightInU = 2,
                PowerDrawW = 500,
                WeightKg = 20
            };

            var result = await service.ValidateDevicePlacementAsync(movedDto, excludeDeviceId: existing.Id);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateDevice_ExceedsPowerLimit_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context, maxPowerW: 1000, maxCoolingBtu: 50000);
            var service = new RackValidationService(context);

            var dto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Serwer GPU",
                Type = DeviceType.Server,
                StartU = 1,
                HeightInU = 2,
                PowerDrawW = 1200,
                WeightKg = 30
            };

            var result = await service.ValidateDevicePlacementAsync(dto);

            Assert.False(result.IsValid);
            Assert.Contains("limit mocy", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDevice_ExceedsWeightLimit_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context, maxWeightKg: 50);
            context.Devices.Add(new Device
            {
                RackId = rack.Id,
                Name = "UPS 1",
                Type = DeviceType.UPS,
                StartU = 1,
                HeightInU = 3,
                PowerDrawW = 0,
                WeightKg = 35
            });
            await context.SaveChangesAsync();

            var service = new RackValidationService(context);
            var dto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Macierz",
                Type = DeviceType.Server,
                StartU = 5,
                HeightInU = 2,
                PowerDrawW = 400,
                WeightKg = 20         
            };

            var result = await service.ValidateDevicePlacementAsync(dto);

            Assert.False(result.IsValid);
            Assert.Contains("udźwig", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateDevice_ExceedsCoolingBtuLimit_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (_, rack) = await SeedBasicRackAsync(context, maxPowerW: 5000, maxCoolingBtu: 2000);
            var service = new RackValidationService(context);

            var dto = new DeviceUpsertDto
            {
                RackId = rack.Id,
                Name = "Gorący serwer",
                Type = DeviceType.Server,
                StartU = 1,
                HeightInU = 2,
                PowerDrawW = 700,          
                WeightKg = 20
            };

            var result = await service.ValidateDevicePlacementAsync(dto);

            Assert.False(result.IsValid);
            Assert.Contains("chłodzenia", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateRack2D_SideBySideWithoutOverlap_ReturnsTrue()
        {
            using var context = CreateInMemoryContext();
            var (dc, _) = await SeedBasicRackAsync(context);          
            var service = new RackValidationService(context);

            var result = await service.ValidateRackPlacementAsync(dc.ID, posX: 1.6, posY: 1.0, widthM: 0.6, depthM: 1.0, rotationDeg: 0);

            Assert.True(result.IsValid);
        }

        [Fact]
        public async Task ValidateRack2D_OverlappingAnotherRack_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (dc, _) = await SeedBasicRackAsync(context);        
            var service = new RackValidationService(context);

            var result = await service.ValidateRackPlacementAsync(dc.ID, posX: 1.4, posY: 1.0, widthM: 0.6, depthM: 1.0, rotationDeg: 0);

            Assert.False(result.IsValid);
            Assert.Contains("Kolizja na planie", result.ErrorMessage);
        }

        [Fact]
        public async Task ValidateRack2D_Rotated90DegExceedsRoomBoundary_ReturnsFalse()
        {
            using var context = CreateInMemoryContext();
            var (dc, _) = await SeedBasicRackAsync(context);     
            var service = new RackValidationService(context);

            var result = await service.ValidateRackPlacementAsync(dc.ID, posX: 5.3, posY: 1.0, widthM: 0.6, depthM: 1.0, rotationDeg: 90);

            Assert.False(result.IsValid);
            Assert.Contains("wystaje poza granice", result.ErrorMessage);
        }
    }
}