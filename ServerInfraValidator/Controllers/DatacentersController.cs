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
    public class DatacentersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DatacentersController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var datacenters = await _context.Datacenters
                .Include(d => d.Racks)
                .ToListAsync();
            return Ok(datacenters);
        }

        [HttpPost]
        public async Task<IActionResult> CreateDatacenter([FromBody] CreateDatacenterDto dto)
        {
            if (dto.RoomWidthM < 2.0 || dto.RoomLengthM < 2.0 || dto.RoomWidthM > 50.0 || dto.RoomLengthM > 50.0)
                return BadRequest("Wymiary serwerowni muszą mieścić się w zakresie od 2 m do 50 m.");

            var dc = new Datacenter
            {
                Name = dto.Name,
                Location = dto.Location,
                RoomWidthM = dto.RoomWidthM,
                RoomLengthM = dto.RoomLengthM
            };
            _context.Datacenters.Add(dc);
            await _context.SaveChangesAsync();
            return Ok(dc);
        }

        [HttpPut("{id}/room")]
        public async Task<IActionResult> UpdateRoomDimensions(int id, [FromBody] UpdateRoomDimensionsDto dto)
        {
            if (dto.RoomWidthM < 2.0 || dto.RoomLengthM < 2.0 || dto.RoomWidthM > 50.0 || dto.RoomLengthM > 50.0)
                return BadRequest("Wymiary serwerowni muszą mieścić się w zakresie od 2 m do 50 m.");

            var dc = await _context.Datacenters
                .Include(d => d.Racks)
                .FirstOrDefaultAsync(d => d.ID == id);

            if (dc == null) return NotFound("Nie znaleziono serwerowni.");

            const double eps = 0.001;
            foreach (var r in dc.Racks)
            {
                var (effW, effD) = RackValidationService.GetEffectiveFootprint(r.WidthM, r.DepthM, r.RotationDeg);
                if (r.PosXM + effW > dto.RoomWidthM + eps || r.PosYM + effD > dto.RoomLengthM + eps)
                {
                    return BadRequest($"Nie można zmniejszyć pomieszczenia – szafa '{r.Name}' wystawałaby poza nowe ściany.");
                }
            }

            dc.RoomWidthM = Math.Round(dto.RoomWidthM, 2);
            dc.RoomLengthM = Math.Round(dto.RoomLengthM, 2);
            await _context.SaveChangesAsync();
            return Ok(dc);
        }
    }
}