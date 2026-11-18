using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DevicesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DevicesController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("add-to-rack")]
        public async Task<IActionResult> AddDeviceToRack([FromBody] Device newDevice)
        {
            // 1. Pobieramy szafę z bazy, by sprawdzić jej parametry
            var rack = await _context.Racks.FindAsync(newDevice.RackId);
            if (rack == null)
                return NotFound("Nie znaleziono szafy o podanym ID.");

            // Wyliczamy, na którym U kończy się nasze urządzenie 
            // (np. Start 10, Wysokość 2 -> zajmuje U10 i U11, więc koniec to 11)
            int newDeviceEndU = newDevice.StartU + newDevice.HeightInU - 1;

            // WALIDACJA 1: Czy urządzenie w ogóle mieści się w gabarytach szafy?
            if (newDevice.StartU < 1 || newDeviceEndU > rack.CapacityU)
            {
                return BadRequest($"Błąd walidacji: Urządzenie wystaje poza szafę! Szafa ma {rack.CapacityU}U.");
            }

            // 2. Pobieramy wszystkie inne urządzenia, które już wiszą w tej szafie
            var existingDevices = await _context.Devices
                .Where(d => d.RackId == newDevice.RackId)
                .ToListAsync();

            // WALIDACJA 2: Sprawdzamy kolizję (nakładanie się przedziałów matematycznych)
            foreach (var device in existingDevices)
            {
                int existingEndU = device.StartU + device.HeightInU - 1;

                // Matematyczny warunek nakładania się dwóch odcinków (A i B) to:
                // StartA <= KoniecB ORAZ KoniecA >= StartB
                bool isOverlap = newDevice.StartU <= existingEndU && newDeviceEndU >= device.StartU;

                if (isOverlap)
                {
                    return BadRequest($"Kolizja U! Próbujesz wstawić na jednostkach U{newDevice.StartU}-U{newDeviceEndU}, " +
                                      $"ale koliduje to z '{device.Name}' (zajmuje U{device.StartU}-U{existingEndU}).");
                }
            }

            // WALIDACJA 3: Bilans mocy (Power Draw)
            // Sumujemy pobór mocy wszystkich urządzeń zamontowanych już w szafie
            int currentPowerDraw = existingDevices.Sum(d => d.PowerDrawW);

            if (currentPowerDraw + newDevice.PowerDrawW > rack.MaxPowerCapacityW)
            {
                return BadRequest($"Błąd walidacji: Przekroczono limit mocy szafy! " +
                                  $"Szafa pozwala na maksymalnie {rack.MaxPowerCapacityW}W. " +
                                  $"Obecnie zużywa {currentPowerDraw}W, a próbujesz dodać sprzęt o poborze {newDevice.PowerDrawW}W.");
            }

            // 3. Brak kolizji i limit mocy zachowany - montujemy sprzęt w szafie
            _context.Devices.Add(newDevice);
            await _context.SaveChangesAsync();

            return Ok($"Sukces! '{newDevice.Name}' zostało poprawnie zamontowane w szafie.");
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDevice(int id)
        {
            var device = await _context.Devices.FindAsync(id);
            if (device == null) return NotFound("Nie znaleziono urządzenia.");

            // Najpierw usuwamy kable podpięte do tego urządzenia (wymóg DeleteBehavior.Restrict)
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