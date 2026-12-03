using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DeviceTemplatesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DeviceTemplatesController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] DeviceType? type = null)
        {
            var query = _context.DeviceTemplates.AsQueryable();
            if (type.HasValue)
                query = query.Where(t => t.Type == type.Value);

            var list = await query
                .OrderBy(t => t.Type)
                .ThenBy(t => t.Manufacturer)
                .ThenBy(t => t.ModelName)
                .ToListAsync();

            return Ok(list);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDeviceTemplateDto dto)
        {
            if (dto.HeightInU < 1)
                return BadRequest("Wysokość urządzenia musi wynosić minimum 1U.");
            if (dto.PowerDrawW < 0 || dto.WeightKg < 0 || dto.MaxOutputPowerW < 0)
                return BadRequest("Parametry mocy i wagi nie mogą być ujemne.");

            var template = new DeviceTemplate
            {
                Manufacturer = dto.Manufacturer.Trim(),
                ModelName = dto.ModelName.Trim(),
                Type = dto.Type,
                HeightInU = dto.HeightInU,
                PowerDrawW = dto.PowerDrawW,
                WeightKg = dto.WeightKg,
                MaxOutputPowerW = (dto.Type == DeviceType.PDU || dto.Type == DeviceType.UPS) ? dto.MaxOutputPowerW : 0,
                Description = dto.Description?.Trim()
            };

            _context.DeviceTemplates.Add(template);
            await _context.SaveChangesAsync();
            return Ok(template);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var template = await _context.DeviceTemplates.FindAsync(id);
            if (template == null) return NotFound("Nie znaleziono szablonu urządzenia.");

            _context.DeviceTemplates.Remove(template);
            await _context.SaveChangesAsync();
            return Ok($"Usunięto szablon '{template.Manufacturer} {template.ModelName}'.");
        }

        [HttpPost("seed-defaults")]
        public async Task<IActionResult> SeedDefaults()
        {
            int added = await SeedDefaultTemplatesAsync(_context);
            return Ok(new { Message = $"Dodano {added} domyślnych modeli do katalogu sprzętu.", AddedCount = added });
        }

        // [AI: Gemini] Wygenerowanie listy 17 przykładowych modeli sprzętu i ich parametrów katalogowych (zweryfikowano pod kątem spójności typów).
        public static async Task<int> SeedDefaultTemplatesAsync(AppDbContext context)
        {
            var defaults = new List<DeviceTemplate>
            {
                new() { Manufacturer = "Dell", ModelName = "PowerEdge R650", Type = DeviceType.Server, HeightInU = 1, PowerDrawW = 650, WeightKg = 19.5, Description = "Serwer obliczeniowy 1U (2x Xeon)" },
                new() { Manufacturer = "Dell", ModelName = "PowerEdge R750", Type = DeviceType.Server, HeightInU = 2, PowerDrawW = 850, WeightKg = 28.0, Description = "Uniwersalny serwer 2U (2x PSU 800W)" },
                new() { Manufacturer = "Dell", ModelName = "PowerEdge R750xa", Type = DeviceType.Server, HeightInU = 2, PowerDrawW = 1400, WeightKg = 34.0, Description = "Serwer GPU 2U (obliczenia AI/ML)" },
                new() { Manufacturer = "HPE", ModelName = "ProLiant DL360 Gen11", Type = DeviceType.Server, HeightInU = 1, PowerDrawW = 600, WeightKg = 17.0, Description = "Serwer aplikacyjny/web 1U" },
                new() { Manufacturer = "HPE", ModelName = "ProLiant DL380 Gen11", Type = DeviceType.Server, HeightInU = 2, PowerDrawW = 900, WeightKg = 29.0, Description = "Serwer bazodanowy/storage 2U" },
                new() { Manufacturer = "Supermicro", ModelName = "Storage SSG-640P", Type = DeviceType.Server, HeightInU = 4, PowerDrawW = 1200, WeightKg = 48.0, Description = "Macierz dyskowa 4U (36 zatok LFF)" },

                new() { Manufacturer = "Cisco", ModelName = "Nexus 93180YC-FX3", Type = DeviceType.Switch, HeightInU = 1, PowerDrawW = 260, WeightKg = 8.2, Description = "Switch ToR 48x25G SFP28 + 6x100G" },
                new() { Manufacturer = "Arista", ModelName = "7050SX3-48YC8", Type = DeviceType.Switch, HeightInU = 1, PowerDrawW = 190, WeightKg = 7.8, Description = "Switch ToR L3 48p 25G" },
                new() { Manufacturer = "Ubiquiti", ModelName = "UniFi Pro Aggregation", Type = DeviceType.Switch, HeightInU = 1, PowerDrawW = 100, WeightKg = 4.7, Description = "Switch agregacyjny 28x10G SFP+" },

                new() { Manufacturer = "CyberPower", ModelName = "PDU41005 (10A)", Type = DeviceType.PDU, HeightInU = 1, PowerDrawW = 0, WeightKg = 3.8, MaxOutputPowerW = 2300, Description = "Listwa zarządzana 230V / 10A" },
                new() { Manufacturer = "APC", ModelName = "Rack PDU 2G AP8959 (16A)", Type = DeviceType.PDU, HeightInU = 1, PowerDrawW = 0, WeightKg = 4.5, MaxOutputPowerW = 3680, Description = "Listwa zarządzana 230V / 16A" },
                new() { Manufacturer = "Eaton", ModelName = "ePDU G3 Managed (32A)", Type = DeviceType.PDU, HeightInU = 1, PowerDrawW = 0, WeightKg = 5.5, MaxOutputPowerW = 7360, Description = "Listwa wysokiej mocy 230V / 32A" },

                new() { Manufacturer = "APC", ModelName = "Smart-UPS SRT 3000VA", Type = DeviceType.UPS, HeightInU = 2, PowerDrawW = 0, WeightKg = 31.0, MaxOutputPowerW = 2700, Description = "UPS Online podwójnej konwersji 2.7 kW" },
                new() { Manufacturer = "APC", ModelName = "Smart-UPS SRT 5000VA", Type = DeviceType.UPS, HeightInU = 3, PowerDrawW = 0, WeightKg = 55.0, MaxOutputPowerW = 4500, Description = "UPS Online podwójnej konwersji 4.5 kW" },
                new() { Manufacturer = "Eaton", ModelName = "9PX 6000i RT3U", Type = DeviceType.UPS, HeightInU = 3, PowerDrawW = 0, WeightKg = 48.0, MaxOutputPowerW = 5400, Description = "UPS Online 3U 5.4 kW" },

                new() { Manufacturer = "Cisco", ModelName = "Catalyst 8300-1N1S", Type = DeviceType.Router, HeightInU = 1, PowerDrawW = 180, WeightKg = 9.5, Description = "Router brzegowy WAN / SD-WAN" },
                new() { Manufacturer = "Juniper", ModelName = "MX204 Universal Router", Type = DeviceType.Router, HeightInU = 1, PowerDrawW = 300, WeightKg = 10.6, Description = "Router rdzeniowy 1U (4x100G + 8x10G)" }
            };

            var existingKeys = await context.DeviceTemplates
                .Select(t => (t.Manufacturer + "|" + t.ModelName).ToLower())
                .ToListAsync();
            var existingSet = existingKeys.ToHashSet();

            var toAdd = defaults
                .Where(d => !existingSet.Contains((d.Manufacturer + "|" + d.ModelName).ToLower()))
                .ToList();

            if (toAdd.Any())
            {
                context.DeviceTemplates.AddRange(toAdd);
                await context.SaveChangesAsync();
            }

            return toAdd.Count;
        }
    }
}