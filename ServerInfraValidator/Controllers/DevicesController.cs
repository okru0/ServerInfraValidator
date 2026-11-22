using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
using ServerInfraValidator.Models;
using ServerInfraValidator.Services;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DevicesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly RackValidationService _validationService;

        public DevicesController(AppDbContext context, RackValidationService validationService)
        {
            _context = context;
            _validationService = validationService;
        }

        [HttpPost("add-to-rack")]
        public async Task<IActionResult> AddDeviceToRack([FromBody] DeviceUpsertDto dto)
        {
            var validation = await _validationService.ValidateDevicePlacementAsync(dto);
            if (!validation.IsValid)
                return BadRequest(validation.ErrorMessage);

            var newDevice = new Device
            {
                RackId = dto.RackId,
                Name = dto.Name,
                Type = dto.Type,
                StartU = dto.StartU,
                HeightInU = dto.HeightInU,
                PowerDrawW = dto.PowerDrawW,
                WeightKg = dto.WeightKg,
                MaxOutputPowerW = dto.MaxOutputPowerW
            };

            _context.Devices.Add(newDevice);
            await _context.SaveChangesAsync();

            return Ok(newDevice);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateDevice(int id, [FromBody] DeviceUpsertDto dto)
        {
            var device = await _context.Devices.FindAsync(id);
            if (device == null) return NotFound("Nie znaleziono urządzenia.");

            var validation = await _validationService.ValidateDevicePlacementAsync(dto, excludeDeviceId: id);
            if (!validation.IsValid)
                return BadRequest(validation.ErrorMessage);

            device.RackId = dto.RackId;
            device.Name = dto.Name;
            device.Type = dto.Type;
            device.StartU = dto.StartU;
            device.HeightInU = dto.HeightInU;
            device.PowerDrawW = dto.PowerDrawW;
            device.WeightKg = dto.WeightKg;
            device.MaxOutputPowerW = dto.MaxOutputPowerW;

            await _context.SaveChangesAsync();
            return Ok(device);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDevice(int id)
        {
            var device = await _context.Devices.FindAsync(id);
            if (device == null) return NotFound("Nie znaleziono urządzenia.");

            var powerConns = await _context.PowerConnections
                .Where(c => c.ConsumerDeviceId == id || c.ProviderDeviceId == id)
                .ToListAsync();
            var netConns = await _context.NetworkConnections
                .Where(c => c.SourceDeviceId == id || c.TargetDeviceId == id)
                .ToListAsync();

            _context.PowerConnections.RemoveRange(powerConns);
            _context.NetworkConnections.RemoveRange(netConns);
            _context.Devices.Remove(device);

            await _context.SaveChangesAsync();
            return Ok($"Usunięto urządzenie '{device.Name}' wraz z powiązanymi połączeniami.");
        }
    }
}