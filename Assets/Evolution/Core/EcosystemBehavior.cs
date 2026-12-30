using System;
namespace Evolution.Core
{
    public sealed partial class Simulation
    {
        readonly SpatialIndex ecologyIndex;
        void SteerEcology()
        {
            wandering ??= new bool[cells.Length];
            ecologyIndex.Build(cells, Count, Tick);
            steersPlayer = Observation.TryFind(this, ControlledId, out steeredPlayer);
            PhaseNow(); UpdateSun(); // The cells share them, so both must be ready before they are split.
            Workers.Run(Count, steer ??= SteerCells);
            // Random draws keep their order whatever the number of cores.
            for (int i = 0; i < Count; i++) if (wandering[i]) cells[i].TargetHeading += random.Range(-.12f, .12f);
        }
        bool[] wandering;
        bool steersPlayer;
        Cell steeredPlayer;
        Action<int, int, int> steer;
        // A cell reads its neighbours but changes only its own course.
        void SteerCells(int part, int from, int to)
        {
            for (int i = from; i < to; i++) {
                wandering[i] = false;
                if (cells[i].BondParentId != 0 || cells[i].Spore) continue;
                if (steersPlayer && Observation.SameOrganism(steeredPlayer, cells[i])) {
                    cells[i].Activity = CellActivity.Wandering; cells[i].TargetId = 0; continue;
                }
                if ((Tick + cells[i].Id) % 4 != 0) continue;
                ref Cell c = ref cells[i]; c.TargetId = 0; c.Activity = CellActivity.Foraging;
                float range = Ecology.SenseRadius(c.Genes), nearestThreat = range * range, preyScore = float.NegativeInfinity;
                int threat = -1, prey = -1;
                var query = ecologyIndex.Nearby(c, range);
                while (query.Next(out int j, out float x, out float z)) {
                    float dx = Observation.PeriodicDelta(x - c.X, config.WorldSize);
                    float dz = Observation.PeriodicDelta(z - c.Z, config.WorldSize), d2 = dx * dx + dz * dz;
                    if (d2 > range * range) continue;
                    ref readonly Cell other = ref cells[j];
                    if (other.Age >= config.MaxAge) continue;
                    if (Ecology.CanHunt(other, c) && Ecology.Attack(other) > .35f * c.Genes.Size * Ecology.Defense(c, colonies.Protection(i))
                        && d2 < nearestThreat) { threat = j; nearestThreat = d2; }
                    if (!Ecology.CanHunt(c, other)) continue;
                    float score = Ecology.Attack(c) / (other.Genes.Size * (1 + Ecology.Defense(other, colonies.Protection(j))))
                        * (1 + other.Frailty) - .18f * (float)Math.Sqrt(d2);
                    if (score > preyScore) { prey = j; preyScore = score; }
                }
                if (threat >= 0) {
                    c.Activity = CellActivity.Fleeing; c.TargetId = cells[threat].Id;
                    float dx = Observation.PeriodicDelta(c.X - cells[threat].X, config.WorldSize);
                    float dz = Observation.PeriodicDelta(c.Z - cells[threat].Z, config.WorldSize);
                    // Small cells make for the nearest shell instead of simply running.
                    int shell = config.Skeletons && FitsShell(c) ? Skeletons.Nearest(c.X, c.Z, config.WorldSize, range * 2) : -1;
                    if (shell >= 0) { dx = Observation.PeriodicDelta(Skeletons[shell].X - c.X, config.WorldSize); dz = Observation.PeriodicDelta(Skeletons[shell].Z - c.Z, config.WorldSize); }
                    c.TargetHeading = (float)Math.Atan2(dz, dx);
                } else if (prey >= 0 && preyScore > .05f && c.Energy < Biology.Capacity(c.Genes) * .9f) {
                    c.Activity = CellActivity.Hunting; c.TargetId = cells[prey].Id;
                    c.TargetHeading = (float)Math.Atan2(Observation.PeriodicDelta(cells[prey].Z - c.Z, config.WorldSize),
                        Observation.PeriodicDelta(cells[prey].X - c.X, config.WorldSize));
                } else if (c.PartnerId != 0 && !Symbiosis.Hosts(c) && colonies.TryGetIndex(c.PartnerId, out int host)
                    && Apart(c, cells[host]) > Symbiosis.KeepDistance) {
                    // The guest keeps to its host; the host looks for light as before.
                    c.TargetHeading = (float)Math.Atan2(Observation.PeriodicDelta(cells[host].Z - c.Z, config.WorldSize),
                        Observation.PeriodicDelta(cells[host].X - c.X, config.WorldSize));
                } else {
                    // Sample a small gradient including actual depleted resources, sunlight and physiological stress.
                    float best = HabitatValue(c, c.X, c.Z); float heading = c.TargetHeading;
                    float distance = Math.Min(range, config.WorldSize * .25f);
                    float cos = (float)Math.Cos(c.Heading) * distance, sin = (float)Math.Sin(c.Heading) * distance;
                    for (int n = 0; n < 8; n++) {
                        float h = c.Heading + n * .7853982f;
                        float x = Wrap(c.X + cos), z = Wrap(c.Z + sin);
                        float turned = (cos - sin) * .70710678f; sin = (cos + sin) * .70710678f; cos = turned; // Next eighth of a turn.
                        float score = HabitatValue(c, x, z) - .03f * Math.Abs(n < 4 ? n : n - 8);
                        if (score > best) { best = score; heading = h; }
                    }
                    c.TargetHeading = heading; wandering[i] = true;
                }
            }
        }
        void DiffuseResources()
        {
            float rate = Math.Min(.2f, config.StepSeconds * .08f * (1 + 4 * Storminess));
            for (int i = 0; i < nutrients.Length; i++) {
                int right = i / config.GridSize * config.GridSize + (i % config.GridSize + 1) % config.GridSize;
                int below = (i + config.GridSize) % nutrients.Length;
                Mix(nutrients, i, right, rate); Mix(nutrients, i, below, rate);
                Mix(organicEnergy, i, right, rate); Mix(organicEnergy, i, below, rate);
            }
        }
        static void Mix(float[] field, int a, int b, float rate)
        {
            float flux = (field[a] - field[b]) * rate; field[a] -= flux; field[b] += flux;
        }
        float HabitatValue(in Cell c, float x, float z)
        {
            var s = EnvironmentAt(x, z); int tile = TileAt(x, z);
            float efficiency = Biology.Efficiency(c.Genes, s.Temperature);
            float food = Math.Min(3, nutrients[tile]) * Biology.SubstrateYieldAt(c.Genes, efficiency)
                + Math.Min(6, organicEnergy[tile]) * Biology.OrganicAssimilationAt(c.Genes, efficiency);
            return food * .2f + Ecology.PhotoRateAt(c, s, efficiency) - Ecology.Stress(c, s) * 2
                - .03f * Math.Abs(s.Temperature - c.Genes.PreferredTemperature) * (1 - .65f * c.Genes.ThermalTolerance);
        }
        void Hunt()
        {
            ecologyIndex.Build(cells, Count, Tick);
            for (int n = 0; n < Count; n++) {
                int i = (int)((n + Tick) % Count);
                if ((IsPlayerOrganism(cells[i]) && !cells[i].Attacking) || cells[i].Consumed || cells[i].Age >= config.MaxAge || cells[i].Genes.Predation <= Ecology.HuntingThreshold
                    || cells[i].Energy >= Biology.Capacity(cells[i].Genes) * .97f) continue;
                float reach = colonies.TouchReach(cells[i].Genes); int target = -1; float nearest = reach * reach;
                var query = ecologyIndex.Nearby(cells[i], reach);
                while (query.Next(out int j, out float x, out float z)) {
                    float dx = Observation.PeriodicDelta(cells[i].X - x, config.WorldSize);
                    float dz = Observation.PeriodicDelta(cells[i].Z - z, config.WorldSize);
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= nearest || !Ecology.CanHunt(cells[i], cells[j]) || cells[j].Age >= config.MaxAge) continue;
                    if (colonies.MayBite(cells, i, j, d2) && colonies.Biting(cells, i, j, config.WorldSize)) { nearest = d2; target = j; }
                }
                if (target < 0) continue;
                float before = cells[i].Energy, victimBefore = cells[target].Energy;
                bool killed = Ecology.Bite(ref cells[i], ref cells[target], colonies.Protection(target), config.StepSeconds, out float remains);
                cells[target].Budget.PredationLoss += Math.Max(0, victimBefore - cells[target].Energy);
                cells[i].Budget.Attack += Ecology.AttackCost(cells[i].Genes) * config.StepSeconds;
                cells[i].AttackLastStep = 1; cells[target].DamageLastStep = 1;
                cells[i].AttackTargetId = cells[target].Id; cells[target].DamageSourceId = cells[i].Id;
                float gain = Math.Max(0, cells[i].Energy - before + Ecology.AttackCost(cells[i].Genes) * config.StepSeconds);
                cells[i].Digestion = Math.Min(1, cells[i].Digestion + gain * .7f);
                cells[i].Budget.Prey += gain; cells[i].FoodLastStep += gain; cells[i].AssimilatedEnergy += gain;
                pendingRemains[Tile(cells[target])] += remains;
                if (killed) {
                    PredationDeaths++;
                    if (PredationDeaths == 1 || PredationDeaths % 500 == 0) // Hunting is common; the chronicle keeps milestones.
                        Journal.AddAt(cells[target].X, cells[target].Z, Tick + 1, EvolutionRecordKind.Predation, cells[i].LineageId, cells[target].LineageId);
                }
            }
        }
    }
}
