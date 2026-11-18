using Microsoft.AspNetCore.Mvc;
using ServerInfraValidator.Services;

namespace ServerInfraValidator.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SpofController : ControllerBase
    {
        private readonly SpofAnalysisService _spofService;

        public SpofController(SpofAnalysisService spofService)
        {
            _spofService = spofService;
        }

        [HttpGet("analyze/{deviceId}")]
        public async Task<IActionResult> AnalyzeDevice(int deviceId)
        {
            var report = await _spofService.AnalyzeDeviceAsync(deviceId);
            if (report == null) return NotFound("Nie znaleziono urządzenia.");

            return Ok(report);
        }

        [HttpGet("analyze-rack/{rackId}")]
        public async Task<IActionResult> AnalyzeRack(int rackId)
        {
            var report = await _spofService.AnalyzeRackAsync(rackId);
            if (report == null) return NotFound("Nie znaleziono szafy.");

            return Ok(report);
        }
    }
}