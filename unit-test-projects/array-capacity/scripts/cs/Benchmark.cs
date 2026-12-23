using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using Godot.Collections;
using Array = Godot.Collections.Array;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TruelyInteractive.ArrayCapacity;

/// <summary>
/// Benchmark of Array Capacity: median of 30 runs (after 5 warm-up runs) per case, 100000 int appends.
/// Not a check. Prints one line per case: BENCH case median_usec=n capacity=c. Quits itself. Same as scripts/gd/Benchmark.gd.
/// </summary>
public partial class Benchmark : Node
{
    private const int N = 100000;
    private const int Warmup = 5;
    private const int Runs = 30;

    private int _capacity;

    public override void _Ready()
    {
        Bench("array_append", ArrayAppend);
        Bench("array_capacity_append", ArrayCapacityAppend);
        Bench("typed_append", TypedAppend);
        Bench("typed_capacity_append", TypedCapacityAppend);
        Bench("array_resize_index", ArrayResizeIndex);
        GetTree().Quit();
    }

    private void Bench(string caseName, Func<long> body)
    {
        var times = new List<long>();
        for (int run = 0; run < Warmup + Runs; run++)
        {
            long elapsed = body();
            if (run >= Warmup)
            {
                times.Add(elapsed);
            }
        }
        times.Sort();
        long median = (times[Runs / 2 - 1] + times[Runs / 2]) / 2;
        GD.Print($"BENCH {caseName} median_usec={median} capacity={_capacity}");
    }

    private long ArrayAppend()
    {
        var stopwatch = Stopwatch.StartNew();
        var items = new Array();
        for (int i = 0; i < N; i++)
        {
            items.Add(i);
        }
        long elapsed = (long)stopwatch.Elapsed.TotalMicroseconds;
        _capacity = items.Capacity;
        return elapsed;
    }

    private long ArrayCapacityAppend()
    {
        var stopwatch = Stopwatch.StartNew();
        var items = Array.WithCapacity(N);
        for (int i = 0; i < N; i++)
        {
            items.Add(i);
        }
        long elapsed = (long)stopwatch.Elapsed.TotalMicroseconds;
        _capacity = items.Capacity;
        return elapsed;
    }

    private long TypedAppend()
    {
        var stopwatch = Stopwatch.StartNew();
        var items = new Array<int>();
        for (int i = 0; i < N; i++)
        {
            items.Add(i);
        }
        long elapsed = (long)stopwatch.Elapsed.TotalMicroseconds;
        _capacity = items.Capacity;
        return elapsed;
    }

    private long TypedCapacityAppend()
    {
        var stopwatch = Stopwatch.StartNew();
        var items = Array.WithCapacity<int>(N);
        for (int i = 0; i < N; i++)
        {
            items.Add(i);
        }
        long elapsed = (long)stopwatch.Elapsed.TotalMicroseconds;
        _capacity = items.Capacity;
        return elapsed;
    }

    private long ArrayResizeIndex()
    {
        var stopwatch = Stopwatch.StartNew();
        var items = new Array();
        items.Resize(N);
        for (int i = 0; i < N; i++)
        {
            items[i] = i;
        }
        long elapsed = (long)stopwatch.Elapsed.TotalMicroseconds;
        _capacity = items.Capacity;
        return elapsed;
    }
}
