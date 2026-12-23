using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Threading;
using Godot;
using Godot.Collections;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TruelyInteractive.PackedArrayViews;

/// <summary>
/// Benchmark of Packed Array Views (#682): reading a packed array in C# as a copy (T[]) and as a view (PackedArray&lt;T&gt;).
/// Not a check. 1,000 calls per measurement, GC time included, warm-up first. Prints one line per case:
/// BENCH case value unit (median of the repeats in this process). Quits itself.
/// Row 1: 1,000,000-row int column, GetColumnValues(0).AsInt64Array().
/// Row 2: same column, GetColumnValues(0).AsPackedArray&lt;long&gt;().
/// Row 3: engine SetCell on that column with a view alive, and with view and Variant disposed: static memory and time.
/// Row 4: n = 16, 32, 64, then doubling up to 1024: copy vs. view on a held Variant. Break-even: the smallest n from which
/// the view is faster at every larger measured n.
/// Row 5 (#702): Image 1024 x 1024 RGBA8 (4 MiB), Image.GetData() (copy) vs. Image.GetDataPacked() (view).
/// </summary>
public partial class Benchmark : Node
{
    private const int Rows = 1_000_000;
    private const int Calls = 1000;
    private const int LargeRepeats = 3;
    private const int SmallRepeats = 31;
    private const int MaxSmallSize = 1024;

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
        string ownConfig = typeof(Benchmark).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "?";
        GD.Print($"BENCHINFO rows={Rows} bytes={Rows * sizeof(long)} calls={Calls} large_repeats={LargeRepeats} small_repeats={SmallRepeats} godotsharp={apiConfig} project={ownConfig} server_gc={GCSettings.IsServerGC} gc_latency={GCSettings.LatencyMode} runtime={System.Environment.Version}");

        var table = new DataTable();
        table.AddColumn("id", Variant.Type.Int);
        var ids = new long[Rows];
        for (int i = 0; i < Rows; i++)
        {
            ids[i] = i;
        }
        // A Variant passed to SetColumnValues keeps a reference on the buffer until it is disposed.
        using (Variant values = Variant.From(ids))
        {
            table.SetColumnValues(0, values);
        }
        GD.Print($"BENCHINFO table_rows={table.GetRowCount()}");

        RowOneAndTwo(table);
        RowThree(table);
        RowFour();
        RowFive();
        GD.Print($"BENCHINFO sink={_sink}");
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
            for (int i = 0; i < Calls; i++)
            {
                body();
            }
            Thread.Sleep(150);
        }
    }

    private static Result Median(Action body, int repeats)
    {
        WarmUp(body);
        var results = new List<Result>();
        for (int i = 0; i < repeats; i++)
        {
            results.Add(Measure(body));
        }
        results.Sort((a, b) => a.TicksPerCall.CompareTo(b.TicksPerCall));
        Result median = results[repeats / 2];
        // Allocation and gen-2 count: the largest of the repeats, so no collection is hidden.
        foreach (Result result in results)
        {
            median.BytesPerCall = Math.Max(median.BytesPerCall, result.BytesPerCall);
            median.Gen2 = Math.Max(median.Gen2, result.Gen2);
        }
        return median;
    }

    private static double Microseconds(double ticks) => ticks * 1_000_000.0 / Stopwatch.Frequency;

    private static double Nanoseconds(double ticks) => ticks * 1_000_000_000.0 / Stopwatch.Frequency;

    private static void RowOneAndTwo(DataTable table)
    {
        Result copy = Median(() =>
        {
            using Variant column = table.GetColumnValues(0);
            long[] values = column.AsInt64Array();
            _sink += values[Rows - 1];
        }, LargeRepeats);
        Print("row1_copy_time", Microseconds(copy.TicksPerCall), "us/call");
        Print("row1_copy_alloc", copy.BytesPerCall, "B/call");
        Print("row1_copy_gen2", copy.Gen2, "collections/1000calls");

        Result view = Median(() =>
        {
            using Variant column = table.GetColumnValues(0);
            using PackedArray<long> values = column.AsPackedArray<long>();
            _sink += values.AsReadOnlySpan()[Rows - 1];
        }, SmallRepeats);
        Print("row2_view_time", Microseconds(view.TicksPerCall), "us/call");
        Print("row2_view_alloc", view.BytesPerCall, "B/call");
        Print("row2_view_gen2", view.Gen2, "collections/1000calls");

        // Split of row 2: the view alone on a held Variant, and GetColumnValues alone.
        using Variant held = table.GetColumnValues(0);
        Result viewOnly = Median(() =>
        {
            using PackedArray<long> values = held.AsPackedArray<long>();
            _sink += values.AsReadOnlySpan()[Rows - 1];
        }, SmallRepeats);
        Print("row2_view_only_time", Microseconds(viewOnly.TicksPerCall), "us/call");
        Print("row2_view_only_alloc", viewOnly.BytesPerCall, "B/call");
        Result getOnly = Median(() =>
        {
            using Variant column = table.GetColumnValues(0);
            _sink += (long)column.VariantType;
        }, SmallRepeats);
        Print("row2_get_column_only_time", Microseconds(getOnly.TicksPerCall), "us/call");
        Print("row2_get_column_only_alloc", getOnly.BytesPerCall, "B/call");
    }

    private static void SetCellRound(DataTable table, bool keepView, int value, ref long ticks, ref long staticBytes)
    {
        Variant column = table.GetColumnValues(0);
        PackedArray<long> view = column.AsPackedArray<long>();
        _sink += view.AsReadOnlySpan()[Rows - 1];
        column.Dispose();
        if (!keepView)
        {
            view.Dispose();
        }
        ulong before = OS.GetStaticMemoryUsage();
        long start = Stopwatch.GetTimestamp();
        table.SetCell(0, 0, value);
        ticks += Stopwatch.GetTimestamp() - start;
        staticBytes += (long)(OS.GetStaticMemoryUsage() - before);
        view.Dispose();
    }

    private static void RowThree(DataTable table)
    {
        foreach (bool keepView in new[] { true, false })
        {
            string name = keepView ? "row3_view_alive" : "row3_disposed";
            long ticks = 0;
            long staticBytes = 0;
            for (int i = 0; i < 50; i++)
            {
                SetCellRound(table, keepView, i, ref ticks, ref staticBytes);
            }
            var times = new List<double>();
            var bytes = new List<double>();
            for (int repeat = 0; repeat < LargeRepeats; repeat++)
            {
                ticks = 0;
                staticBytes = 0;
                for (int i = 0; i < Calls; i++)
                {
                    SetCellRound(table, keepView, i, ref ticks, ref staticBytes);
                }
                times.Add(Microseconds((double)ticks / Calls));
                bytes.Add((double)staticBytes / Calls);
            }
            times.Sort();
            bytes.Sort();
            Print($"{name}_static", bytes[LargeRepeats / 2], "B/call");
            Print($"{name}_time", times[LargeRepeats / 2], "us/call");
        }
    }

    private static void RowFour()
    {
        int breakEven = 0;
        for (int size = 16; size <= MaxSmallSize; size *= 2)
        {
            int n = size;
            using Variant held = Variant.From(new long[n]);
            Result copy = Median(() =>
            {
                long[] values = held.AsInt64Array();
                _sink += values[n - 1];
            }, SmallRepeats);
            Result view = Median(() =>
            {
                using PackedArray<long> values = held.AsPackedArray<long>();
                _sink += values.AsReadOnlySpan()[n - 1];
            }, SmallRepeats);
            Print($"row4_copy_n{n}", Nanoseconds(copy.TicksPerCall), "ns/call");
            Print($"row4_view_n{n}", Nanoseconds(view.TicksPerCall), "ns/call");
            Print($"row4_copy_alloc_n{n}", copy.BytesPerCall, "B/call");
            Print($"row4_view_alloc_n{n}", view.BytesPerCall, "B/call");
            if (view.TicksPerCall >= copy.TicksPerCall)
            {
                breakEven = 0;
            }
            else if (breakEven == 0)
            {
                breakEven = n;
            }
        }
        // 16 means the view is faster at every size: break-even below 16. 0: not faster at the largest size.
        Print("row4_breakeven", breakEven, "elements");
    }

    private static void RowFive()
    {
        Image image = Image.CreateEmpty(1024, 1024, false, Image.Format.Rgba8);
        image.Fill(new Color(0.25f, 0.5f, 0.75f, 1.0f));
        Print("row5_image_bytes", image.GetDataSize(), "B");
        Result copy = Median(() =>
        {
            byte[] data = image.GetData();
            _sink += data[data.Length - 1];
        }, LargeRepeats);
        Print("row5_copy_time", Microseconds(copy.TicksPerCall), "us/call");
        Print("row5_copy_alloc", copy.BytesPerCall, "B/call");
        Print("row5_copy_gen2", copy.Gen2, "collections/1000calls");
        Result view = Median(() =>
        {
            using PackedArray<byte> data = image.GetDataPacked();
            _sink += data.AsReadOnlySpan()[data.Count - 1];
        }, SmallRepeats);
        Print("row5_view_time", Microseconds(view.TicksPerCall), "us/call");
        Print("row5_view_alloc", view.BytesPerCall, "B/call");
        Print("row5_view_gen2", view.Gen2, "collections/1000calls");
    }
}
