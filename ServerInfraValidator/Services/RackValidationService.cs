using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using ServerInfraValidator.DTOs;
using ServerInfraValidator.Models;

namespace ServerInfraValidator.Services
{
    public record ValidationResult(bool IsValid, string? ErrorMessage = null);

    public class RackValidationService
    {
        public const double WattsToBtuFactor = 3.412;
        private const double Eps = 0.001;
        private readonly AppDbContext _context;

        public RackValidationService(AppDbContext context)
        {
            _context = context;
        }

        public static (double EffWidth, double EffDepth) GetEffectiveFootprint(double widthM, double depthM, int rotationDeg)
        {
            int norm = ((rotationDeg % 360) + 360) % 360;
            return (norm == 90 || norm == 270) ? (depthM, widthM) : (widthM, depthM);
        }

        // [AI: Gemini] Konsultacja obsługi tolerancji zmiennoprzecinkowej (Eps) w teście kolizji AABB dla szaf ustawianych na styk.
        public async Task<ValidationResult> ValidateRackPlacementAsync(
            int datacenterId,
            double posX,
            double posY,
            double widthM,
            double depthM,
            int rotationDeg,
            int? excludeRackId = null)
        {
            if (widthM < 0.4 || widthM > 2.0 || depthM < 0.4 || depthM > 2.0)
                return new ValidationResult(false, "Wymiary szafy muszą mieścić się w zakresie 0.4 m – 2.0 m.");

            int normRot = ((rotationDeg % 360) + 360) % 360;
            if (normRot != 0 && normRot != 90 && normRot != 180 && normRot != 270)
                return new ValidationResult(false, "Obrót szafy musi wynosić 0°, 90°, 180° lub 270°.");

            var dc = await _context.Datacenters.FindAsync(datacenterId);
            if (dc == null)
                return new ValidationResult(false, $"Serwerownia o ID {datacenterId} nie istnieje.");

            var (effW, effD) = GetEffectiveFootprint(widthM, depthM, normRot);

            if (posX < -Eps || posY < -Eps || posX + effW > dc.RoomWidthM + Eps || posY + effD > dc.RoomLengthM + Eps)
            {
                return new ValidationResult(false,
                    $"Szafa ({effW:F2}m × {effD:F2}m w punkcie X={posX:F2}m, Y={posY:F2}m) wystaje poza granice pomieszczenia ({dc.RoomWidthM:F2}m × {dc.RoomLengthM:F2}m).");
            }

            var otherRacks = await _context.Racks
                .Where(r => r.DatacenterId == datacenterId && (!excludeRackId.HasValue || r.Id != excludeRackId.Value))
                .ToListAsync();

            foreach (var other in otherRacks)
            {
                var (otherW, otherD) = GetEffectiveFootprint(other.WidthM, other.DepthM, other.RotationDeg);
                bool overlap = posX < other.PosXM + otherW - Eps &&
                               posX + effW > other.PosXM + Eps &&
                               posY < other.PosYM + otherD - Eps &&
                               posY + effD > other.PosYM + Eps;

                if (overlap)
                {
                    return new ValidationResult(false,
                        $"Kolizja na planie pokoju! Wybrana pozycja nachodzi na szafę '{other.Name}' (X={other.PosXM:F2}m, Y={other.PosYM:F2}m).");
                }
            }

            return new ValidationResult(true);
        }

        public async Task<ValidationResult> ValidateDevicePlacementAsync(DeviceUpsertDto dto, int? excludeDeviceId = null)
        {
            if (dto.HeightInU < 1)
                return new ValidationResult(false, "Wysokość urządzenia musi wynosić minimum 1U.");
            if (dto.PowerDrawW < 0 || dto.WeightKg < 0 || dto.MaxOutputPowerW < 0)
                return new ValidationResult(false, "Parametry mocy i wagi nie mogą być ujemne.");

            var rack = await _context.Racks.FindAsync(dto.RackId);
            if (rack == null)
                return new ValidationResult(false, $"Nie znaleziono szafy o ID {dto.RackId}.");

            int newEndU = dto.StartU + dto.HeightInU - 1;

            if (dto.StartU < 1 || newEndU > rack.CapacityU)
            {
                return new ValidationResult(false,
                    $"Urządzenie (U{dto.StartU}-U{newEndU}) nie mieści się w szafie o wysokości {rack.CapacityU}U.");
            }

            var existingDevices = await _context.Devices
                .Where(d => d.RackId == dto.RackId && (!excludeDeviceId.HasValue || d.Id != excludeDeviceId.Value))
                .ToListAsync();

            foreach (var device in existingDevices)
            {
                int existingEndU = device.StartU + device.HeightInU - 1;
                bool isOverlap = dto.StartU <= existingEndU && newEndU >= device.StartU;

                if (isOverlap)
                {
                    return new ValidationResult(false,
                        $"Kolizja U! Zakres U{dto.StartU}-U{newEndU} nachodzi na '{device.Name}' (U{device.StartU}-U{existingEndU}).");
                }
            }

            int totalPowerW = existingDevices.Sum(d => d.PowerDrawW) + dto.PowerDrawW;
            if (totalPowerW > rack.MaxPowerCapacityW)
            {
                return new ValidationResult(false,
                    $"Przekroczono limit mocy szafy: {totalPowerW}W / {rack.MaxPowerCapacityW}W.");
            }

            double totalWeightKg = existingDevices.Sum(d => d.WeightKg) + dto.WeightKg;
            if (totalWeightKg > rack.MaxWeightKg)
            {
                return new ValidationResult(false,
                    $"Przekroczono dopuszczalny udźwig szafy: {totalWeightKg:F1}kg / {rack.MaxWeightKg:F1}kg.");
            }

            double totalHeatBtu = totalPowerW * WattsToBtuFactor;
            if (totalHeatBtu > rack.MaxCoolingCapacityBtu)
            {
                return new ValidationResult(false,
                    $"Przekroczono wydajność chłodzenia szafy: {totalHeatBtu:F0} BTU/h / {rack.MaxCoolingCapacityBtu:F0} BTU/h.");
            }

            return new ValidationResult(true);
        }

        public static RackMetricsDto BuildRackMetrics(Rack rack)
        {
            int usedPowerW = rack.Devices.Sum(d => d.PowerDrawW);
            return new RackMetricsDto
            {
                RackId = rack.Id,
                Name = rack.Name,
                DatacenterId = rack.DatacenterId,
                CapacityU = rack.CapacityU,
                UsedU = rack.Devices.Sum(d => d.HeightInU),
                UsedPowerW = usedPowerW,
                MaxPowerCapacityW = rack.MaxPowerCapacityW,
                UsedWeightKg = Math.Round(rack.Devices.Sum(d => d.WeightKg), 2),
                MaxWeightKg = rack.MaxWeightKg,
                HeatOutputBtu = Math.Round(usedPowerW * WattsToBtuFactor, 1),
                MaxCoolingCapacityBtu = rack.MaxCoolingCapacityBtu,
                WidthM = rack.WidthM,
                DepthM = rack.DepthM,
                PosXM = rack.PosXM,
                PosYM = rack.PosYM,
                RotationDeg = rack.RotationDeg,
                Devices = rack.Devices.OrderByDescending(d => d.StartU).ToList()
            };
        }
    }
}