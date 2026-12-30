using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

// Counts Present() calls from Windows event tracing (no game injection).
sealed class FpsMonitor : IDisposable
{
    static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    readonly Dictionary<int, List<DateTime>> frames = new();
    // NVIDIA Reflex PCL Stats: games mark each real (rendered) frame here
    static readonly Guid Pcl = new("0D216F06-82A6-4D49-BC4F-8F38AE56EFAB");
    readonly Dictionary<int, Queue<DateTime>> real = new();
    readonly TraceEventSession session = new("GameOsdSession");

    public FpsMonitor()
    {
        session.EnableProvider(Dxgi);
        session.EnableProvider(D3D9);
        session.EnableProvider(Pcl);
        session.Source.AllEvents += OnEvent;
        session.Source.Dynamic.All += OnMarker;
        new Thread(() => session.Source.Process()) { IsBackground = true }.Start();
    }

    void OnEvent(TraceEvent e)
    {
        int id = (int)e.ID;
        bool present = (e.ProviderGuid == Dxgi && (id == 42 || id == 55))
                    || (e.ProviderGuid == D3D9 && id == 1);
        if (!present) return;
        lock (frames)
        {
            if (!frames.TryGetValue(e.ProcessID, out var list))
                frames[e.ProcessID] = list = new();
            list.Add(e.TimeStamp);
            int old = list.FindIndex(t => (e.TimeStamp - t).TotalSeconds <= 30);
            if (old > 0) list.RemoveRange(0, old);
        }
    }

    void OnMarker(TraceEvent e)
    {
        // marker 0 = simulation start, sent once per rendered frame
        if (e.ProviderGuid != Pcl || e.PayloadByName("Marker") is not object m
            || Convert.ToInt32(m) != 0) return;
        lock (real)
        {
            if (!real.TryGetValue(e.ProcessID, out var q)) real[e.ProcessID] = q = new();
            q.Enqueue(e.TimeStamp);
            while ((e.TimeStamp - q.Peek()).TotalSeconds > 1) q.Dequeue();
        }
    }

    // Rendered FPS without generated frames; 0 if the game sends no markers
    public double RealFps(int pid)
    {
        lock (real)
        {
            if (!real.TryGetValue(pid, out var q) || q.Count < 2) return 0;
            var last = q.Last();
            double span = (last - q.Peek()).TotalSeconds;
            return (DateTime.Now - last).TotalSeconds > 3 || span <= 0 ? 0 : (q.Count - 1) / span;
        }
    }

    public (double fps, double low, double[] times) Read(int pid)
    {
        DateTime[] s;
        lock (frames)
        {
            if (!frames.TryGetValue(pid, out var list)) return (0, 0, Array.Empty<double>());
            s = list.ToArray();
        }
        if (s.Length < 2 || (DateTime.Now - s[^1]).TotalSeconds > 3)
            return (0, 0, Array.Empty<double>());

        var times = s.Skip(1).Select((t, i) => (t - s[i]).TotalMilliseconds).ToArray();
        int n = 0; double sum = 0;
        for (int i = times.Length - 1; i >= 0 && sum < 1000; i--) { sum += times[i]; n++; }
        // 1% low: average of the slowest 1% of frames in the last 30 s
        double worst = times.OrderByDescending(x => x).Take(Math.Max(1, times.Length / 100)).Average();
        return (sum > 0 ? n * 1000 / sum : 0, worst > 0 ? 1000 / worst : 0,
                times.TakeLast(120).ToArray());
    }

    public void Dispose() => session.Dispose();
}
