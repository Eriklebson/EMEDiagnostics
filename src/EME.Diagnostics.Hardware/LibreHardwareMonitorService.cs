using System.Diagnostics;
using System.Runtime.InteropServices;
using EME.Diagnostics.Core.Models;
using EME.Diagnostics.Core.Services;
using EME.HardwareDatabase.Services;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Psu.Corsair;

namespace EME.Diagnostics.Hardware;

public sealed class LibreHardwareMonitorService : IHardwareMonitor
{
    private static readonly TimeSpan PsuRetryInterval = TimeSpan.FromSeconds(30);
    private readonly Computer _computer;
    private readonly HardwareMappingResolver _mapping = new();
    private readonly CpuSensorMappingResolver _cpuMapping = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CorsairPsuGroup? _psuGroup;
    private DateTimeOffset _psuNextAttempt = DateTimeOffset.MinValue;
    private string _psuStatus = "Fonte não verificada";
    private readonly Dictionary<string, float> _psuLastGoodValues = new();
    private bool _disposed;

    public LibreHardwareMonitorService()
    {
        DiagnosticLogger.Clear();
        DiagnosticLogger.Log("=== Inicio da inicializacao ===");

        EnsureHardwareDatabase();

        DiagnosticLogger.Log("Criando Computer LHM...");
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
            IsNetworkEnabled = false,
            IsControllerEnabled = true
        };

        try
        {
            DiagnosticLogger.Log("Chamando _computer.Open()...");
            _computer.Open();
            DiagnosticLogger.Log("_computer.Open() OK");
        }
        catch (Exception ex)
        {
            DiagnosticLogger.Log($"FALHA no _computer.Open(): {ex.GetType().Name}: {ex.Message}");
            throw;
        }

        DiagnosticLogger.Log("Chamando _cpuMapping.Load()...");
        _cpuMapping.Load();
        DiagnosticLogger.Log($"_cpuMapping.Load() concluido. Vendor: {_cpuMapping.DetectedVendor ?? "(null)"}, Arch: {_cpuMapping.DetectedArchitecture ?? "(null)"}");
    }

    /// <summary>
    /// Inicializa o grupo de fontes digitais (Corsair HXi/RMi) de forma isolada do <see cref="Computer"/>.
    /// O iCUE segura o dispositivo HID e faz o <c>CorsairPsuGroup</c> lançar <c>ProtocolError</c>;
    /// como o objetivo é não derrubar a inicialização geral, a falha vira status e é tentada de novo
    /// periodicamente (por exemplo quando o usuário fecha o iCUE).
    /// </summary>
    private void EnsurePsuGroup()
    {
        if (_psuGroup is not null || DateTimeOffset.Now < _psuNextAttempt) return;
        _psuNextAttempt = DateTimeOffset.Now + PsuRetryInterval;

        try
        {
            var group = new CorsairPsuGroup(new InMemorySettings());
            if (group.Hardware.Count == 0)
            {
                group.Close();
                _psuStatus = "Nenhuma fonte digital detectada";
                DiagnosticLogger.Log("PSU: nenhum dispositivo compativel encontrado");
            }
            else
            {
                _psuGroup = group;
                _psuStatus = "ok";
                DiagnosticLogger.Log($"PSU: {group.Hardware.Count} dispositivo(s) inicializado(s): {string.Join(", ", group.Hardware.Select(h => h.Name))}");
            }
        }
        catch (Exception ex)
        {
            DiagnosticLogger.Log($"PSU: falha ao inicializar ({ex.GetType().Name}: {ex.Message})");
            _psuStatus = IsCorsairSoftwareRunning()
                ? "iCUE ativo — feche o iCUE para ler a fonte"
                : $"Fonte indisponível: {ex.Message}";
        }
    }

    /// <summary>
    /// Valor do sensor da fonte com retenção do último bom: leituras nulas ou zeradas
    /// (transientes do barramento HID) não sobrescrevem o último valor válido conhecido.
    /// </summary>
    private float? ResolvedSensorValue(IHardware hardware, ISensor sensor)
    {
        if (hardware.HardwareType != HardwareType.Psu) return sensor.Value;

        var value = sensor.Value;
        var usable = value.HasValue && (sensor.SensorType switch
        {
            SensorType.Power or SensorType.Voltage or SensorType.Current or SensorType.Temperature => value > 0,
            _ => true
        });

        var key = sensor.Identifier.ToString();
        if (usable)
        {
            _psuLastGoodValues[key] = value!.Value;
            return value;
        }
        return _psuLastGoodValues.TryGetValue(key, out var lastGood) ? lastGood : value;
    }

    private static bool IsCorsairSoftwareRunning()
    {
        try
        {
            return Process.GetProcessesByName("iCUE").Length > 0
                || Process.GetProcessesByName("Corsair.Service").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private sealed class InMemorySettings : ISettings
    {
        private readonly Dictionary<string, string> _values = new();

        public bool Contains(string name) => _values.ContainsKey(name);
        public void SetValue(string name, string value) => _values[name] = value;
        public string GetValue(string name, string value) => _values.TryGetValue(name, out var stored) ? stored : value;
        public void Remove(string name) => _values.Remove(name);
    }

    private static void EnsureHardwareDatabase()
    {
        try
        {
            DiagnosticLogger.Log("Chamando EnsureHardwareDatabase...");
            new HardwareDatabaseUpdateService().EnsureHardwareDatabase();

            var dbPath = EME.HardwareDatabase.Shared.Constants.DatabasePath;
            DiagnosticLogger.Log($"DB existe: {File.Exists(dbPath)}, Tamanho: {(File.Exists(dbPath) ? new System.IO.FileInfo(dbPath).Length.ToString() : "N/A")}");
        }
        catch (Exception ex)
        {
            DiagnosticLogger.Log($"FALHA no EnsureHardwareDatabase: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public async Task<HardwareSnapshot> CaptureAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsurePsuGroup();
            var all = Enumerate(_computer.Hardware)
                .Concat(_psuGroup?.Hardware ?? (IReadOnlyList<IHardware>)Array.Empty<IHardware>())
                .ToArray();
            DiagnosticLogger.Log($"Hardware enumerados: {all.Length} dispositivos");
            foreach (var hw in all)
                DiagnosticLogger.Log($"  HW: [{hw.HardwareType}] {hw.Name} (sensors: {hw.Sensors.Length})");

            foreach (var hardware in all) hardware.Update();

            var cpu = all.FirstOrDefault(x => x.HardwareType == HardwareType.Cpu);
            if (cpu != null)
            {
                DiagnosticLogger.Log($"CPU detectada: '{cpu.Name}'");
                _cpuMapping.DetectCpu(cpu.Name);
                DiagnosticLogger.Log($"DetectCpu -> Vendor: {_cpuMapping.DetectedVendor ?? "(null)"}, Arch: {_cpuMapping.DetectedArchitecture ?? "(null)"}");

                // Log todos os sensores da CPU
                foreach (var s in cpu.Sensors)
                    DiagnosticLogger.Log($"  CPU Sensor: [{s.SensorType}] '{s.Name}' = {s.Value?.ToString() ?? "null"} (min: {s.Min?.ToString() ?? "null"}, max: {s.Max?.ToString() ?? "null"})");
            }
            var gpu = all.FirstOrDefault(x => x.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel);
            var memory = all.FirstOrDefault(x => x.HardwareType == HardwareType.Memory);
            var motherboard = all.FirstOrDefault(x => x.HardwareType == HardwareType.Motherboard);
            _mapping.DetectMotherboard(motherboard?.Name);
            var fans = all.SelectMany(x => x.Sensors)
                .Where(x => x.SensorType == SensorType.Fan && x.Value is >= 0)
                .Select(x => (Sensor: x, Mapping: _mapping.ResolveFan(x.Name)))
                .Select(x => new FanMetric(x.Mapping.Name, x.Sensor.Value ?? 0, x.Mapping.Category))
                .ToArray();

            var devices = all
                .Select(hardware => new HardwareDeviceSnapshot(
                    hardware.Name,
                    hardware.HardwareType.ToString(),
                    hardware.Identifier.ToString(),
                    FindParentName(_computer.Hardware, hardware),
                    hardware.Sensors
                        .OrderBy(sensor => sensor.SensorType)
                        .ThenBy(sensor => sensor.Name)
                        .Select(sensor => new SensorMetric(
                            sensor.Name,
                            sensor.SensorType.ToString(),
                            ResolvedSensorValue(hardware, sensor),
                            sensor.Min,
                            sensor.Max,
                            GetUnit(sensor.SensorType),
                            sensor.Identifier.ToString()))
                        .ToArray()))
                .OrderBy(device => DeviceOrder(device.Type))
                .ThenBy(device => device.Name)
                .ToArray();

            var (storageReadMBs, storageWriteMBs) = FindStorageThroughput(all);
            var (storageUsedGb, storageFreeGb, storageTotalGb) = FindSystemDriveCapacity();
            return new HardwareSnapshot(
                DateTimeOffset.Now,
                ToMetric(cpu, "CPU não detectada"),
                ToMetric(gpu, "GPU não detectada"),
                ReadMemory(memory, "Memory Used"),
                ReadMemory(memory, "Memory Available") + ReadMemory(memory, "Memory Used"),
                FindMemoryTemperature(all),
                FindStorageTemperature(all),
                FindStorageLoad(all),
                storageReadMBs,
                storageWriteMBs,
                storageUsedGb,
                storageFreeGb,
                storageTotalGb,
                fans,
                devices,
                _psuStatus);
        }
        finally { _gate.Release(); }
    }

    private static (double UsedGb, double FreeGb, double TotalGb) FindSystemDriveCapacity()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrWhiteSpace(root)) return (0, 0, 0);
            var drive = new DriveInfo(root);
            if (!drive.IsReady || drive.TotalSize <= 0) return (0, 0, 0);
            const double bytesPerGb = 1024d * 1024d * 1024d;
            var total = drive.TotalSize / bytesPerGb;
            var free = drive.AvailableFreeSpace / bytesPerGb;
            return (Math.Max(0, total - free), free, total);
        }
        catch (Exception ex)
        {
            DiagnosticLogger.Log($"Falha ao ler capacidade da unidade do sistema: {ex.Message}");
            return (0, 0, 0);
        }
    }

    private ComponentMetric ToMetric(IHardware? hardware, string fallback)
    {
        if (hardware is null)
        {
            DiagnosticLogger.Log($"ToMetric: hardware null, fallback='{fallback}'");
            return new(fallback, null, null, null, null);
        }
        var isCpu = hardware.HardwareType == HardwareType.Cpu;
        if (isCpu)
        {
            var tempSensorName = _cpuMapping.GetTempSensorName();
            var tempFallbacks = _cpuMapping.GetTempFallbacks();
            var powerSensorName = _cpuMapping.GetPowerSensorName();
            var load = Find(hardware, SensorType.Load, "Total", "Core");
            var temp = _cpuMapping.FindSensor(hardware, SensorType.Temperature, tempSensorName ?? "Core", tempFallbacks);
            var clock = Find(hardware, SensorType.Clock, "Core", "GPU");
            var power = _cpuMapping.FindSensor(hardware, SensorType.Power, powerSensorName ?? "Package", ["GPU"]);

            DiagnosticLogger.Log($"ToMetric CPU: tempSensorName='{tempSensorName}', tempFallbacks=[{(tempFallbacks.Length > 0 ? string.Join(", ", tempFallbacks) : "(vazio)")}], powerSensorName='{powerSensorName}'");
            DiagnosticLogger.Log($"ToMetric CPU: load={load?.ToString() ?? "null"}, temp={temp?.ToString() ?? "null"}, clock={clock?.ToString() ?? "null"}, power={power?.ToString() ?? "null"}");

            return new(hardware.Name, load, temp, clock, power);
        }
        return new(
            hardware.Name,
            Find(hardware, SensorType.Load, "Total", "Core"),
            Find(hardware, SensorType.Temperature, "Core", "Hot Spot"),
            Find(hardware, SensorType.Clock, "Core", "GPU"),
            Find(hardware, SensorType.Power, "Package", "GPU"));
    }

    private static double ReadMemory(IHardware? memory, string name) =>
        memory?.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Data && x.Name.Contains(name, StringComparison.OrdinalIgnoreCase))?.Value ?? 0;

    private static double? FindMemoryTemperature(IHardware[] all)
    {
        var memoryHardware = all.FirstOrDefault(x => x.HardwareType == HardwareType.Memory);
        var temp = memoryHardware?.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Value.HasValue)?.Value;
        if (temp.HasValue) return temp;
        var dimm = all.SelectMany(x => x.Sensors)
            .FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Name.Contains("DIMM", StringComparison.OrdinalIgnoreCase) && x.Value.HasValue);
        return dimm?.Value ?? all.SelectMany(x => x.Sensors)
            .FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) && x.Value.HasValue)?.Value;
    }

    private static double? FindStorageTemperature(IHardware[] all)
    {
        return all.Where(x => x.HardwareType == HardwareType.Storage)
            .SelectMany(x => x.Sensors)
            .FirstOrDefault(x => x.SensorType == SensorType.Temperature && x.Value.HasValue)?.Value;
    }

    private static double? FindStorageLoad(IHardware[] all)
    {
        var sensors = all.Where(x => x.HardwareType == HardwareType.Storage)
            .SelectMany(x => x.Sensors)
            .Where(x => x.SensorType == SensorType.Load && x.Value.HasValue)
            .ToArray();
        var activity = sensors.FirstOrDefault(s =>
            s.Name.Contains("Active", StringComparison.OrdinalIgnoreCase) ||
            s.Name.Contains("Activity", StringComparison.OrdinalIgnoreCase));
        if (activity?.Value.HasValue == true) return activity.Value;
        return sensors.FirstOrDefault(s =>
            !s.Name.Contains("Used", StringComparison.OrdinalIgnoreCase) &&
            !s.Name.Contains("Percentage", StringComparison.OrdinalIgnoreCase))?.Value;
    }

    private static (double? ReadMBs, double? WriteMBs) FindStorageThroughput(IHardware[] all)
    {
        var sensors = all.Where(x => x.HardwareType == HardwareType.Storage)
            .SelectMany(x => x.Sensors)
            .Where(x => x.SensorType == SensorType.Throughput && x.Value.HasValue)
            .ToArray();
        var read = sensors.FirstOrDefault(s => s.Name.Contains("Read", StringComparison.OrdinalIgnoreCase))?.Value;
        var write = sensors.FirstOrDefault(s => s.Name.Contains("Write", StringComparison.OrdinalIgnoreCase))?.Value;
        return (read / (1024.0 * 1024.0), write / (1024.0 * 1024.0));
    }

    private static double? Find(IHardware hardware, SensorType type, params string[] priorities)
    {
        var sensors = hardware.Sensors.Where(x => x.SensorType == type && x.Value.HasValue).ToArray();
        foreach (var priority in priorities)
        {
            var match = sensors.FirstOrDefault(x => x.Name.Contains(priority, StringComparison.OrdinalIgnoreCase));
            if (match?.Value is float value) return value;
        }
        return sensors.FirstOrDefault()?.Value;
    }

    private static IEnumerable<IHardware> Enumerate(IEnumerable<IHardware> roots)
    {
        foreach (var root in roots)
        {
            yield return root;
            foreach (var child in Enumerate(root.SubHardware)) yield return child;
        }
    }

    private static string? FindParentName(IEnumerable<IHardware> roots, IHardware target)
    {
        foreach (var root in roots)
        {
            if (root.SubHardware.Contains(target)) return root.Name;
            var nested = FindParentName(root.SubHardware, target);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static int DeviceOrder(string type) => type switch
    {
        nameof(HardwareType.Cpu) => 0,
        nameof(HardwareType.GpuNvidia) or nameof(HardwareType.GpuAmd) or nameof(HardwareType.GpuIntel) => 1,
        nameof(HardwareType.Memory) => 2,
        nameof(HardwareType.Motherboard) => 3,
        nameof(HardwareType.SuperIO) or nameof(HardwareType.EmbeddedController) => 4,
        nameof(HardwareType.Storage) => 5,
        nameof(HardwareType.Network) => 6,
        _ => 20
    };

    private static string GetUnit(SensorType type) => type switch
    {
        SensorType.Voltage => "V",
        SensorType.Current => "A",
        SensorType.Clock => "MHz",
        SensorType.Load => "%",
        SensorType.Temperature => "°C",
        SensorType.Fan => "RPM",
        SensorType.Flow => "L/h",
        SensorType.Control => "%",
        SensorType.Level => "%",
        SensorType.Power => "W",
        SensorType.Data => "GB",
        SensorType.SmallData => "MB",
        SensorType.Factor => "",
        SensorType.Frequency => "Hz",
        SensorType.Throughput => "B/s",
        SensorType.TimeSpan => "s",
        SensorType.Energy => "mWh",
        SensorType.Noise => "dBA",
        SensorType.Conductivity => "µS/cm",
        SensorType.Humidity => "%",
        _ => ""
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _computer.Close();
        _psuGroup?.Close();
        _psuGroup = null;
        _gate.Dispose();
    }
}
