using Microsoft.AspNetCore.Mvc;
using ServerInfraValidator.Data;
using ServerInfraValidator.Models;
using Microsoft.EntityFrameworkCore;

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

        [HttpPost]
        public async Task<IActionResult> CreateDatacenter([FromBody] Datacenter datacenter)
        {
            _context.Datacenters.Add(datacenter);
            await _context.SaveChangesAsync();
            return Ok(datacenter);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var datacenters = await _context.Datacenters
                .Include(d => d.Racks)
                .ToListAsync();
            return Ok(datacenters);
        }
    }
}