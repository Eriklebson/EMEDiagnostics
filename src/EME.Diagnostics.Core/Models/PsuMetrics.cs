using System.Text.RegularExpressions;

namespace EME.Diagnostics.Core.Models;

/// <summary>
/// Leituras consolidadas de uma fonte digital (ex.: Corsair HXi/RMi via LibreHardwareMonitor).
/// Valores derivados (<c>LoadPercent</c>, <c>EfficiencyPercent</c>, <c>WallWatts</c>) são
/// estimativas e devem ser exibidos com o prefixo <c>≈</c>.
/// </summary>
public sealed record PsuReadings(
    string? Name,
    double? OutputWatts,
    double? InputVolts,
    double? VrmTemperature,
    double? CaseTemperature,
    double? FanRpm,
    double? RatedWattage,
    double? LoadPercent,
    double? EfficiencyPercent,
    double? WallWatts,
    string Status);

/// <summary>
/// Coleta e deriva métricas de fontes digitais. A fonte não informa corrente de entrada
/// (o comando IN_AMPS não existe na HX850i), então consumo da tomada e eficiência são
/// estimados a partir da potência de saída medida e da curva mínima 80+ Platinum.
/// </summary>
public static class PsuMetrics
{
    // Âncoras da curva mínima 80+ Platinum (carga % → eficiência %), interpolação linear.
    private static readonly (double Load, double Efficiency)[] PlatinumCurve =
    [
        (10, 90),
        (20, 92),
        (50, 94),
        (100, 90)
    ];

    public static PsuReadings Read(HardwareSnapshot snapshot)
    {
        var status = string.IsNullOrWhiteSpace(snapshot.PsuStatus) ? "Fonte não verificada" : snapshot.PsuStatus;
        var device = snapshot.Devices.FirstOrDefault(candidate =>
            candidate.Type.Equals("Psu", StringComparison.OrdinalIgnoreCase)
            || candidate.Type.Contains("PowerSupply", StringComparison.OrdinalIgnoreCase)
            || candidate.Name.Contains(" PSU", StringComparison.OrdinalIgnoreCase));

        if (device is null)
            return new PsuReadings(null, null, null, null, null, null, null, null, null, null, status);

        var sensors = device.Sensors;
        var output = MatchedValue(sensors, "Power", "Total watts", "Total Output", "Total Power", "Power");
        var inputVolts = MatchedValue(sensors, "Voltage", "Input", "Entrada");
        var vrm = MatchedValue(sensors, "Temperature", "VRM");
        var caseTemperature = MatchedValue(sensors, "Temperature", "Case");
        var fan = MatchedValue(sensors, "Fan", "Case");
        var rated = RatedWattage(device.Name);

        double? load = output.HasValue && rated is > 0
            ? Math.Clamp(output.Value / rated.Value * 100, 0, 100)
            : null;
        var efficiency = load.HasValue ? EfficiencyPercent(load.Value) : null;
        double? wall = output.HasValue && efficiency is > 0
            ? output.Value / (efficiency.Value / 100)
            : null;

        return new PsuReadings(
            device.Name,
            output,
            inputVolts,
            vrm,
            caseTemperature,
            fan,
            rated,
            load,
            efficiency,
            wall,
            status);
    }

    /// <summary>Capacidade nominal em watts extraída do nome (ex.: "Corsair HX850i" → 850).</summary>
    public static double? RatedWattage(string deviceName)
    {
        var match = Regex.Match(deviceName, @"\d{3,4}");
        if (!match.Success || !double.TryParse(match.Value, out var value)) return null;
        return value is >= 150 and <= 3000 ? value : null;
    }

    /// <summary>Eficiência estimada (%) por interpolação da curva mínima 80+ Platinum.</summary>
    public static double? EfficiencyPercent(double loadPercent)
    {
        var load = Math.Clamp(loadPercent, 0, 100);
        if (load <= PlatinumCurve[0].Load) return PlatinumCurve[0].Efficiency;
        for (var index = 1; index < PlatinumCurve.Length; index++)
        {
            var (lowLoad, lowEfficiency) = PlatinumCurve[index - 1];
            var (highLoad, highEfficiency) = PlatinumCurve[index];
            if (load > highLoad) continue;
            var ratio = (load - lowLoad) / (highLoad - lowLoad);
            return lowEfficiency + (highEfficiency - lowEfficiency) * ratio;
        }
        return PlatinumCurve[^1].Efficiency;
    }

    /// <summary>Leitura estrita: apenas sensores cujo nome corresponde aos preferidos (sem fallback genérico).</summary>
    private static double? MatchedValue(IEnumerable<SensorMetric> sensors, string type, params string[] preferredNames)
    {
        var available = sensors
            .Where(sensor => sensor.Type.Equals(type, StringComparison.OrdinalIgnoreCase) && sensor.Value.HasValue)
            .ToArray();
        foreach (var preferredName in preferredNames)
        {
            var match = available.FirstOrDefault(sensor => sensor.Name.Contains(preferredName, StringComparison.OrdinalIgnoreCase));
            if (match?.Value is double value) return value;
        }
        return null;
    }
}
