using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ConnectionsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ConnectionsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("power")]
        public async Task<IActionResult> GetPowerConnections()
        {
            var list = await _context.PowerConnections
                .Include(p => p.ConsumerDevice)
                .Include(p => p.ProviderDevice)
                .ToListAsync();
            return Ok(list);
        }

        [HttpPost("power")]
        public async Task<IActionResult> ConnectPower([FromBody] CreatePowerConnectionDto dto)
        {
            if (dto.ConsumerDeviceId == dto.ProviderDeviceId)
                return BadRequest("Nie można podłączyć urządzenia samego do siebie.");

            var consumer = await _context.Devices.FindAsync(dto.ConsumerDeviceId);
            var provider = await _context.Devices.FindAsync(dto.ProviderDeviceId);

            if (consumer == null || provider == null)
                return BadRequest("Jedno z urządzeń nie istnieje.");

            if (provider.Type != DeviceType.PDU && provider.Type != DeviceType.UPS)
                return BadRequest($"Urządzenie '{provider.Name}' ({provider.Type}) nie może dostarczać zasilania (wymagane PDU lub UPS).");

            if (consumer.Type == DeviceType.UPS && provider.Type == DeviceType.PDU)
                return BadRequest("Nieprawidłowa hierarchia: listwa PDU nie może zasilać zasilacza UPS.");

            bool psuAlreadyUsed = await _context.PowerConnections.AnyAsync(p =>
                p.ConsumerDeviceId == dto.ConsumerDeviceId &&
                p.PsuIdentifier.ToLower() == dto.PsuIdentifier.Trim().ToLower());

            if (psuAlreadyUsed)
                return BadRequest($"Wejście '{dto.PsuIdentifier}' w urządzeniu '{consumer.Name}' jest już podłączone.");

            var connection = new PowerConnection
            {
                ConsumerDeviceId = dto.ConsumerDeviceId,
                ProviderDeviceId = dto.ProviderDeviceId,
                PsuIdentifier = dto.PsuIdentifier.Trim()
            };

            _context.PowerConnections.Add(connection);
            await _context.SaveChangesAsync();
            return Ok(connection);
        }

        [HttpDelete("power/{id}")]
        public async Task<IActionResult> DeletePowerConnection(int id)
        {
            var conn = await _context.PowerConnections.FindAsync(id);
            if (conn == null) return NotFound("Nie znaleziono połączenia zasilania.");

            _context.PowerConnections.Remove(conn);
            await _context.SaveChangesAsync();
            return Ok("Odłączono kabel zasilający.");
        }

        [HttpGet("network")]
        public async Task<IActionResult> GetNetworkConnections()
        {
            var list = await _context.NetworkConnections
                .Include(n => n.SourceDevice)
                .Include(n => n.TargetDevice)
                .ToListAsync();
            return Ok(list);
        }

        [HttpPost("network")]
        public async Task<IActionResult> ConnectNetwork([FromBody] CreateNetworkConnectionDto dto)
        {
            if (dto.SourceDeviceId == dto.TargetDeviceId)
                return BadRequest("Nie można podłączyć urządzenia samego do siebie.");

            var source = await _context.Devices.FindAsync(dto.SourceDeviceId);
            var target = await _context.Devices.FindAsync(dto.TargetDeviceId);

            if (source == null || target == null)
                return BadRequest("Jedno z urządzeń nie istnieje.");

            if (target.Type != DeviceType.Switch && target.Type != DeviceType.Router)
                return BadRequest($"Urządzenie docelowe '{target.Name}' ({target.Type}) musi być switchem lub routerem.");

            bool portAlreadyUsed = await _context.NetworkConnections.AnyAsync(n =>
                n.SourceDeviceId == dto.SourceDeviceId &&
                n.PortInfo.ToLower() == dto.PortInfo.Trim().ToLower());

            if (portAlreadyUsed)
                return BadRequest($"Port '{dto.PortInfo}' w urządzeniu '{source.Name}' jest już zajęty.");

            var connection = new NetworkConnection
            {
                SourceDeviceId = dto.SourceDeviceId,
                TargetDeviceId = dto.TargetDeviceId,
                PortInfo = dto.PortInfo.Trim()
            };

            _context.NetworkConnections.Add(connection);
            await _context.SaveChangesAsync();
            return Ok(connection);
        }

        [HttpDelete("network/{id}")]
        public async Task<IActionResult> DeleteNetworkConnection(int id)
        {
            var conn = await _context.NetworkConnections.FindAsync(id);
            if (conn == null) return NotFound("Nie znaleziono połączenia sieciowego.");

            _context.NetworkConnections.Remove(conn);
            await _context.SaveChangesAsync();
            return Ok("Odłączono kabel sieciowy.");
        }
    }
}