using System;
namespace Evolution.Core
{
    // Two lone cells of different kinds keep close: one harvests light, the other gives back what light harvesting needs.
    // Together they catch more sunlight than the first would alone, and both take a share. Nothing else is created.
    public static class Symbiosis
    {
        public const float HostLight = .3f, GuestLight = .18f, // Photosynthesis of the one that feeds and of the one that is fed.
            MeetDistance = 2, PartDistance = 4.5f, KeepDistance = 1.5f,
            HostShare = .2f, GuestShare = .35f; // Extra sunlight, as a share of what the host catches itself.
        static bool Lone(in Cell c) => c.ColonyId == 0 && !c.Spore && !c.Consumed && c.Genes.Predation < .3f;
        public static bool CanHost(in Cell c) => Lone(c) && c.Genes.Photosynthesis >= HostLight;
        public static bool CanVisit(in Cell c) => Lone(c) && c.Genes.Photosynthesis <= GuestLight;
        public static bool Hosts(in Cell c) => c.PartnerId != 0 && c.Genes.Photosynthesis >= HostLight;
    }
    public sealed partial class Simulation
    {
        public int Pairs { get; private set; }
        bool pairsTold;
        float Apart(in Cell a, in Cell b)
        {
            float dx = Observation.PeriodicDelta(a.X - b.X, config.WorldSize), dz = Observation.PeriodicDelta(a.Z - b.Z, config.WorldSize);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
        // Runs after hunting, on its index: nobody has moved since.
        void LiveTogether()
        {
            Pairs = 0;
            for (int i = 0; i < Count; i++) {
                ref Cell host = ref cells[i];
                if (host.PartnerId != 0) {
                    if (!colonies.TryGetIndex(host.PartnerId, out int p) || cells[p].PartnerId != host.Id) { host.PartnerId = 0; continue; }
                    if (!Symbiosis.CanHost(host)) continue; // The host looks after the pair.
                    ref Cell guest = ref cells[p];
                    if (!Symbiosis.CanVisit(guest) || Apart(host, guest) > Symbiosis.PartDistance) { host.PartnerId = guest.PartnerId = 0; continue; }
                    Pairs++; Share(ref host, host.Budget.Light * Symbiosis.HostShare); Share(ref guest, host.Budget.Light * Symbiosis.GuestShare);
                } else if ((Tick + host.Id) % 20 == 0 && Symbiosis.CanHost(host)) {
                    int nearest = -1; float best = Symbiosis.MeetDistance; var query = ecologyIndex.Nearby(host, best);
                    while (query.Next(out int j, out _, out _)) {
                        if (cells[j].PartnerId != 0 || !Symbiosis.CanVisit(cells[j])) continue;
                        float distance = Apart(host, cells[j]);
                        if (distance < best) { best = distance; nearest = j; }
                    }
                    if (nearest >= 0) { host.PartnerId = cells[nearest].Id; cells[nearest].PartnerId = host.Id; Pairs++; }
                }
            }
            if (Pairs < 10 || pairsTold) return;
            pairsTold = true;
            for (int i = 0; i < Count; i++) if (Symbiosis.Hosts(cells[i]) && colonies.TryGetIndex(cells[i].PartnerId, out int guest)) {
                Journal.AddAt(cells[i].X, cells[i].Z, Tick + 1, EvolutionRecordKind.PairsFormed, cells[i].SpeciesId, cells[guest].SpeciesId); break;
            }
        }
        void Share(ref Cell c, float energy)
        {
            energy = Math.Min(energy, Math.Max(0, Biology.Capacity(c.Genes) - c.Energy));
            c.Energy += energy; c.Budget.Partner = energy; c.FoodLastStep += energy; c.AssimilatedEnergy += energy; SunlightEnergy += energy;
        }
    }
}
