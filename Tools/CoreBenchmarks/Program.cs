using System;
using System.Collections.Generic;
using System.Diagnostics;
using Evolution.Core;

// The world a player actually opens: one species, then growth up to the cell limit.
// x10 speed needs 200 steps per second.
if (Array.IndexOf(args, "--sandbox") >= 0) {
    var cfg = Sandbox();
    var sim = new Simulation(cfg, 42, StarterPopulation.Create(cfg, 42));
    for (int minute = 1; minute <= 6; minute++) {
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 1200; i++) sim.Step();
        Console.WriteLine($"sandbox minute={minute} cells={sim.Count} steps_per_second={1200 / timer.Elapsed.TotalSeconds:F0} seed=42");
    }
    return;
}

// Goal 3: does selection work? Usage: --selection <seed> [minutes]. Run one process per seed.
if (Array.IndexOf(args, "--selection") >= 0) {
    int at = Array.IndexOf(args, "--selection");
    uint seed = args.Length > at + 1 ? uint.Parse(args[at + 1]) : 42;
    int minutes = args.Length > at + 2 ? int.Parse(args[at + 2]) : 20;
    var cfg = Sandbox();
    var sim = new Simulation(cfg, seed, StarterPopulation.Create(cfg, seed));
    // Everything is averaged over a whole day (4800 steps): at the end of the night light feeds nobody.
    var intake = new Dictionary<int, float[]>(); int peak = 0, bright = 0, dark = 0; double brightGene = 0, darkGene = 0;
    for (int tick = 1; tick <= minutes * 1200 && sim.Count > 0; tick++) {
        sim.Step(); peak = Math.Max(peak, sim.Count);
        if (tick % 10 == 0) for (int i = 0; i < sim.Count; i++) {
            var c = sim.GetCell(i); float light = OceanEnvironment.Sample(c.X, c.Z, cfg.WorldSize, 0, 22, true).Light;
            if (light > .6f) { bright++; brightGene += c.Genes.Photosynthesis; }
            if (light < .3f) { dark++; darkGene += c.Genes.Photosynthesis; }
            if (!intake.TryGetValue(c.Id, out var eaten)) intake[c.Id] = eaten = new float[4];
            eaten[0] += c.Budget.Light; eaten[1] += c.Budget.Substrate; eaten[2] += c.Budget.Organic; eaten[3] += c.Budget.Prey;
        }
        if (tick % 4800 != 0) continue;
        var share = new int[4]; int fed = 0;
        for (int i = 0; i < sim.Count; i++) {
            if (!intake.TryGetValue(sim.GetCell(i).Id, out var eaten)) continue;
            int best = 0; for (int k = 1; k < 4; k++) if (eaten[k] > eaten[best]) best = k;
            if (eaten[best] > 0) { share[best]++; fed++; }
        }
        string Percent(int k) => $"{100f * share[k] / Math.Max(1, fed):F0}%";
        Console.WriteLine($"selection seed={seed} minute={tick / 1200} cells={sim.Count} peak={peak} limit={cfg.Capacity} "
            + $"photosynthesis_light={brightGene / Math.Max(1, bright):F2} photosynthesis_dark={darkGene / Math.Max(1, dark):F2} "
            + $"live_by_light={Percent(0)} minerals={Percent(1)} remains={Percent(2)} prey={Percent(3)} eaten={sim.PredationDeaths}");
        intake.Clear(); bright = dark = 0; brightGene = darkGene = 0;
    }
    return;
}

// A short stage E workload, separate from the older throughput/stress scenarios below.
if (Array.IndexOf(args, "--stage-e") >= 0) {
    foreach (int count in new[] { 1440, 4096 }) {
        var cfg = new SimulationConfig { Ecosystem = true, OceanZones = true, NaturalEvents = true,
            WorldSize = 120, GridSize = 96, Capacity = 4096, InitialPopulation = count };
        var sim = new Simulation(cfg,42);
        for (int i = 0; i < 20; i++) sim.Step();
        GC.Collect(); long startBytes = GC.GetAllocatedBytesForCurrentThread();
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) sim.Step();
        timer.Stop();
        Console.WriteLine($"stage_e initial={count} final={sim.Count} mean_ms_per_step={timer.Elapsed.TotalMilliseconds/100:F4} allocated_bytes={GC.GetAllocatedBytesForCurrentThread()-startBytes} ticks=100 warmup=20 world=120 grid=96 seed=42");
    }
    return;
}

// Core throughput only: this cannot measure Unity rendering, frame time or Mono/IL2CPP.
foreach (int count in new[] { 1000, 4096, 10000 }) {
    var config = new SimulationConfig { Capacity = count, InitialPopulation = count, GridSize = 64,
        InitialNutrients = 8, NutrientRegeneration = .5f, MaxAge = 10000 };
    var world = new Simulation(config, 42);
    for (int i = 0; i < 100; i++) world.Step();
    var watch = new Stopwatch(); GC.Collect();
    long before = GC.GetAllocatedBytesForCurrentThread();
    watch.Start();
    for (int i = 0; i < 500; i++) world.Step();
    watch.Stop();
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine($"initial={count} final={world.Count} mean_ms_per_step={watch.Elapsed.TotalMilliseconds / 500:F4} allocated_bytes={allocated} colonies={world.ColonyCount} colonial_cells={world.ColonialCells} largest={world.LargestColony} ticks=500 seed=42 grid=64 warmup=100");
}

// Qualitative default-world smoke run, separate from throughput timings above.
var defaultWorld = new Simulation(new SimulationConfig(), 42);
for (int tick = 0; tick < 2000; tick++) defaultWorld.Step();
Console.WriteLine($"default_seed=42 ticks=2000 population={defaultWorld.Count} births={defaultWorld.Births} deaths={defaultWorld.Deaths} colonies={defaultWorld.ColonyCount} colonial_cells={defaultWorld.ColonialCells} largest={defaultWorld.LargestColony}");

static SimulationConfig Sandbox() => new SimulationConfig { Ecosystem = true, OceanZones = true, NaturalEvents = true,
    WorldSize = 120, GridSize = 96 }.WithScarceFood();
