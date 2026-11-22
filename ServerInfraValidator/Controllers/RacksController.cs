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
    public class RacksController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly RackValidationService _validationService;

        public RacksController(AppDbContext context, RackValidationService validationService)
        {
            _context = context;
            _validationService = validationService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllRacks()
        {
            var racks = await _context.Racks
                .Include(r => r.Devices)
                .ToListAsync();

            var result = racks.Select(RackValidationService.BuildRackMetrics).ToList();
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetRackWithDevices(int id)
        {
            var rack = await _context.Racks
                .Include(r => r.Devices)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rack == null)
                return NotFound("Nie znaleziono szafy.");

            return Ok(RackValidationService.BuildRackMetrics(rack));
        }

        [HttpPost]
        public async Task<IActionResult> CreateRack([FromBody] CreateRackDto dto)
        {
            var validation = await _validationService.ValidateRackPlacementAsync(
                dto.DatacenterId, dto.PosXM, dto.PosYM, dto.WidthM, dto.DepthM, dto.RotationDeg);

            if (!validation.IsValid)
                return BadRequest(validation.ErrorMessage);

            var rack = new Rack
            {
                DatacenterId = dto.DatacenterId,
                Name = dto.Name,
                CapacityU = dto.CapacityU,
                MaxPowerCapacityW = dto.MaxPowerCapacityW,
                MaxWeightKg = dto.MaxWeightKg,
                MaxCoolingCapacityBtu = dto.MaxCoolingCapacityBtu,
                WidthM = Math.Round(dto.WidthM, 2),
                DepthM = Math.Round(dto.DepthM, 2),
                PosXM = Math.Round(dto.PosXM, 2),
                PosYM = Math.Round(dto.PosYM, 2),
                RotationDeg = ((dto.RotationDeg % 360) + 360) % 360
            };

            _context.Racks.Add(rack);
            await _context.SaveChangesAsync();
            return Ok(RackValidationService.BuildRackMetrics(rack));
        }

        [HttpPut("{id}/layout")]
        public async Task<IActionResult> UpdateRackLayout(int id, [FromBody] UpdateRackLayoutDto dto)
        {
            var rack = await _context.Racks
                .Include(r => r.Devices)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rack == null) return NotFound("Nie znaleziono szafy.");

            var validation = await _validationService.ValidateRackPlacementAsync(
                rack.DatacenterId, dto.PosXM, dto.PosYM, dto.WidthM, dto.DepthM, dto.RotationDeg, excludeRackId: id);

            if (!validation.IsValid)
                return BadRequest(validation.ErrorMessage);

            rack.WidthM = Math.Round(dto.WidthM, 2);
            rack.DepthM = Math.Round(dto.DepthM, 2);
            rack.PosXM = Math.Round(dto.PosXM, 2);
            rack.PosYM = Math.Round(dto.PosYM, 2);
            rack.RotationDeg = ((dto.RotationDeg % 360) + 360) % 360;

            await _context.SaveChangesAsync();
            return Ok(RackValidationService.BuildRackMetrics(rack));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRack(int id)
        {
            var rack = await _context.Racks
                .Include(r => r.Devices)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rack == null) return NotFound("Nie znaleziono szafy.");

            var deviceIds = rack.Devices.Select(d => d.Id).ToList();
            var powerConns = await _context.PowerConnections
                .Where(c => deviceIds.Contains(c.ConsumerDeviceId) || deviceIds.Contains(c.ProviderDeviceId))
                .ToListAsync();
            var netConns = await _context.NetworkConnections
                .Where(c => deviceIds.Contains(c.SourceDeviceId) || deviceIds.Contains(c.TargetDeviceId))
                .ToListAsync();

            _context.PowerConnections.RemoveRange(powerConns);
            _context.NetworkConnections.RemoveRange(netConns);
            _context.Devices.RemoveRange(rack.Devices);
            _context.Racks.Remove(rack);

            await _context.SaveChangesAsync();
            return Ok($"Usunięto szafę '{rack.Name}' wraz z jej urządzeniami.");
        }
    }
}