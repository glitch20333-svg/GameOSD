using System;
using System.Linq;
using LibreHardwareMonitor.Hardware;

sealed class Sensors : IDisposable
{
    readonly Computer pc = new() { IsCpuEnabled = true, IsGpuEnabled = true };
    public Sensors() => pc.Open();

    public string[] Read()
    {
        foreach (var h in pc.Hardware)
        {
            h.Update();
            foreach (var sub in h.SubHardware) sub.Update();
        }
        var cpu = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        // Prefer a discrete GPU over integrated Intel graphics
        var gpu = pc.Hardware.Where(h => h.HardwareType.ToString().StartsWith("Gpu"))
                    .OrderBy(h => h.HardwareType == HardwareType.GpuIntel).FirstOrDefault();
        return new[]
        {
            $"GPU  {Get(gpu, SensorType.Temperature, "GPU Core")}°C",
            $"CPU  {Get(cpu, SensorType.Temperature, "Package", "Tctl")}°C",
        };
    }

    static string Get(IHardware h, SensorType type, params string[] names)
    {
        var v = h?.Sensors.FirstOrDefault(s => s.SensorType == type && names.Any(s.Name.Contains))?.Value;
        return v is float f ? f.ToString(type == SensorType.Data ? "0.0" : "0") : "--";
    }

    public void Dispose() => pc.Close();
}
