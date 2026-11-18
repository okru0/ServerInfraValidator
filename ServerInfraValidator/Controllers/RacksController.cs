using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // Konieczne do .Include()
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RacksController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RacksController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> CreateRack([FromBody] Rack rack)
        {
            _context.Racks.Add(rack);
            await _context.SaveChangesAsync();
            return Ok(rack);
        }

        // NOWY KOD: Pobieranie szafy po ID wraz z urządzeniami
        [HttpGet("{id}")]
        public async Task<IActionResult> GetRackWithDevices(int id)
        {
            var rack = await _context.Racks
                .Include(r => r.Devices) // Dociąga z bazy wszystkie urządzenia w szafie
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rack == null)
                return NotFound("Nie znaleziono szafy.");

            return Ok(rack);
        }

        [HttpGet]
        public async Task<IActionResult> GetAllRacks()
        {
            var racks = await _context.Racks
                .Include(r => r.Devices)
                .ToListAsync();
            return Ok(racks);
        }
    }
}