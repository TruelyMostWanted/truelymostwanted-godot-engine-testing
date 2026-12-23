using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Threading;
using Godot;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TruelyInteractive.PackedArrayViews;

/// <summary>
/// Benchmark of #704: reading the MultiMesh buffer in C# as a copy (GetBuffer(), float[]) and as a view
/// (Get("buffer").AsPackedArray&lt;float&gt;()). Not a check. Needs a window (no --headless), the renderer comes from the
/// command line (--rendering-method forward_plus | gl_compatibility); the case prefix is taken from the running renderer.
/// 100,000 instances, Transform3D + color. 1,000 calls per measurement, GC time included, warm-up first, median of 5 repeats.
/// Prints BENCH lines and quits itself.
/// </summary>
public partial class MultiMeshBenchmark : Node
{
    private const int Instances = 100_000;
    private const int Calls = 1000;
    private const int Repeats = 5;

    private static long _sink;

    private struct Result
    {
        public double TicksPerCall;
        public double BytesPerCall;
        public int Gen2;
    }

    public override void _Ready()
    {
        string apiConfig = typeof(GodotObject).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "?";
        string ownConfig = typeof(MultiMeshBenchmark).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "?";
        string method = RenderingServer.GetCurrentRenderingMethod();
        string prefix = method == "forward_plus" ? "forward" : method == "gl_compatibility" ? "compat" : method;
        GD.Print($"BENCHINFO renderer={method} driver={RenderingServer.GetCurrentRenderingDriverName()} instances={Instances} calls={Calls} repeats={Repeats} godotsharp={apiConfig} project={ownConfig} server_gc={GCSettings.IsServerGC} gc_latency={GCSettings.LatencyMode} runtime={System.Environment.Version}");

        var multiMesh = new MultiMesh();
        multiMesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
        multiMesh.UseColors = true;
        multiMesh.Mesh = new BoxMesh();
        multiMesh.InstanceCount = Instances;
        for (int i = 0; i < Instances; i += 997)
        {
            multiMesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(i, 0, 0)));
            multiMesh.SetInstanceColor(i, new Color(0.1f, 0.2f, 0.3f));
        }
        float[] probe = multiMesh.GetBuffer();
        GD.Print($"BENCHINFO buffer_floats={probe.Length} buffer_bytes={probe.Length * sizeof(float)}");
        Print($"{prefix}_buffer_bytes", probe.Length * sizeof(float), "B");

        Result copy = Median(() =>
        {
            float[] values = multiMesh.GetBuffer();
            _sink += values.Length;
        });
        Print($"{prefix}_getbuffer_copy_time", Microseconds(copy.TicksPerCall), "us/call");
        Print($"{prefix}_getbuffer_copy_alloc", copy.BytesPerCall, "B/call");
        Print($"{prefix}_getbuffer_copy_gen2", copy.Gen2, "collections/1000calls");

        Result view = Median(() =>
        {
            using Variant buffer = multiMesh.Get("buffer");
            using Godot.Collections.PackedArray<float> values = buffer.AsPackedArray<float>();
            _sink += values.Count;
        });
        Print($"{prefix}_view_time", Microseconds(view.TicksPerCall), "us/call");
        Print($"{prefix}_view_alloc", view.BytesPerCall, "B/call");
        Print($"{prefix}_view_gen2", view.Gen2, "collections/1000calls");

        GD.Print($"BENCHINFO sink={_sink}");
        multiMesh.Dispose();
        GetTree().Quit();
    }

    private static void Print(string caseName, double value, string unit)
    {
        GD.Print($"BENCH {caseName} {value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} {unit}");
    }

    private static Result Measure(Action body)
    {
        int gen2 = GC.CollectionCount(2);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < Calls; i++)
        {
            body();
        }
        long ticks = Stopwatch.GetTimestamp() - start;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
        return new Result
        {
            TicksPerCall = (double)ticks / Calls,
            BytesPerCall = (double)allocated / Calls,
            Gen2 = GC.CollectionCount(2) - gen2,
        };
    }

    // Tiered JIT: methods start unoptimized and are promoted after about 30 calls plus a 100 ms delay.
    private static void WarmUp(Action body)
    {
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 100; i++)
            {
                body();
            }
            Thread.Sleep(150);
        }
    }

    private static Result Median(Action body)
    {
        WarmUp(body);
        var results = new List<Result>();
        for (int i = 0; i < Repeats; i++)
        {
            results.Add(Measure(body));
        }
        results.Sort((a, b) => a.TicksPerCall.CompareTo(b.TicksPerCall));
        Result median = results[Repeats / 2];
        foreach (Result result in results)
        {
            median.BytesPerCall = Math.Max(median.BytesPerCall, result.BytesPerCall);
            median.Gen2 = Math.Max(median.Gen2, result.Gen2);
        }
        return median;
    }

    private static double Microseconds(double ticks) => ticks * 1_000_000.0 / Stopwatch.Frequency;
}
