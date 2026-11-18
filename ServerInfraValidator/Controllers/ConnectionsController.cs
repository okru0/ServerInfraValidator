using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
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
        public async Task<IActionResult> ConnectPower([FromBody] PowerConnection connection)
        {
            if (connection.ConsumerDeviceId == connection.ProviderDeviceId)
                return BadRequest("Nie można podłączyć urządzenia samego do siebie.");

            bool exists = await _context.Devices.AnyAsync(d => d.Id == connection.ConsumerDeviceId) &&
                          await _context.Devices.AnyAsync(d => d.Id == connection.ProviderDeviceId);

            if (!exists) return BadRequest("Jedno z urządzeń nie istnieje.");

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
        public async Task<IActionResult> ConnectNetwork([FromBody] NetworkConnection connection)
        {
            if (connection.SourceDeviceId == connection.TargetDeviceId)
                return BadRequest("Nie można podłączyć urządzenia samego do siebie.");

            bool exists = await _context.Devices.AnyAsync(d => d.Id == connection.SourceDeviceId) &&
                          await _context.Devices.AnyAsync(d => d.Id == connection.TargetDeviceId);

            if (!exists) return BadRequest("Jedno z urządzeń nie istnieje.");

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