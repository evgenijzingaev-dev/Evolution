using System;
using System.Collections.Generic;
using Evolution.Core;
using Evolution.Presentation;
using UnityEngine;
namespace Evolution.Runtime
{
    internal struct WorldSound { public PuffKind Kind; public float X, Z, Size; public int CellId; }
    // Original synthesized atmosphere. No downloaded assets, external libraries, or biology random calls.
    internal sealed class OceanAudio : IDisposable
    {
        readonly GameObject root;
        readonly AudioSource effects, music;
        // One loop per region, mixed by the place the camera looks at.
        readonly AudioSource[] ambience = new AudioSource[RegionMap.Count];
        readonly AudioSource night, storm;
        readonly AudioSource[] places = new AudioSource[2]; // By the kind of place.
        // Voices of the other cells on the screen. Few at a time, so that a crowd stays a murmur.
        readonly AudioSource[] voices = new AudioSource[6];
        const float VoiceGap = .11f;
        float nextVoice; int voice;
        readonly AudioClip birth, nibble, death, feeding, division, bite, hurt, warning, climate, click, brace, boost;
        long lastTick = -1;
        int lastSelected;
        NaturalEvent lastEvent;
        float nextFood, nextBite, nextHurt, nextDanger, nextBrace, nextBoost;
        bool wasDefending, wasBoosting;
        public OceanAudio(Transform parent)
        {
            root = new GameObject("Ocean soundscape"); root.transform.SetParent(parent,false);
            effects = Source();
            for (int i = 0; i < voices.Length; i++) voices[i] = Source();
            music = root.AddComponent<AudioSource>();
            music.playOnAwake = false; music.loop = true; music.volume = 0;
            music.clip = Resources.Load<AudioClip>("FirstTide");
            if (music.clip) music.Play();
            for (int i = 0; i < ambience.Length; i++) {
                var region = (WorldRegion)i;
                ambience[i] = Source(); ambience[i].clip = Loop("Ambience " + (WorldRegion)i, i == (int)WorldRegion.Shallows ? 24000 : 12000, (time, channel) => OceanSound.Ambience(time, channel, region));
                ambience[i].loop = true; ambience[i].volume = 0; ambience[i].Play();
            }
            night = Source(); night.clip = Loop("Night", 12000, OceanSound.Night); night.loop = true; night.volume = 0; night.Play();
            storm = Source(); storm.clip = Loop("Storm", 12000, OceanSound.Storm); storm.loop = true; storm.volume = 0; storm.Play();
            for (int i = 0; i < places.Length; i++) {
                var kind = (PlaceKind)i;
                places[i] = Source(); places[i].clip = Loop("Place " + kind, 12000, (time, channel) => OceanSound.Place(time, channel, kind));
                places[i].loop = true; places[i].volume = 0; places[i].Play();
            }
            birth = Synthesize("Birth",.32f,260,520);
            nibble = Synthesize("Bite nearby",.13f,150,-300);
            death = Synthesize("Death",.6f,210,-190);
            feeding = Synthesize("Assimilation",.18f,320,150);
            division = Synthesize("Cell division",.7f,180,110);
            bite = Synthesize("Capture",.15f,120,-60);
            hurt = Synthesize("Membrane stress",.25f,85,-25);
            warning = Synthesize("Energy warning",.6f,160,-40);
            climate = Synthesize("Ocean change",1.2f,70,45);
            click = Synthesize("Selection",.07f,380,-50);
            brace=Synthesize("Membrane brace",.35f,190,-60);
            boost=Synthesize("Flagellar drive",.3f,110,70);
        }
        AudioSource Source()
        {
            var source = root.AddComponent<AudioSource>(); source.spatialBlend = 0; source.playOnAwake = false; return source;
        }
        // The sound of one region, of the night or of a natural place. The dark ones have no high tones, so half the rate is enough.
        static AudioClip Loop(string name, int rate, Func<double, int, float> wave)
        {
            int frames = Mathf.RoundToInt(OceanSound.LoopSeconds * rate);
            var samples = new float[frames * 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = wave(i / 2 / (double)rate, i % 2);
            var clip = AudioClip.Create(name, frames, 2, rate, false); clip.SetData(samples, 0); return clip;
        }
        static AudioClip Synthesize(string name, float duration, float frequency, float sweep)
        {
            const int rate = 24000;
            int frames = Mathf.RoundToInt(duration * rate);
            var samples = new float[frames];
            for (int i = 0; i < frames; i++) samples[i] = OceanSound.Interaction(i / (double)rate, duration, frequency, sweep);
            var clip = AudioClip.Create(name,frames,1,rate,false); clip.SetData(samples,0); return clip;
        }
        public void Tick(Simulation world, int selected, float volume, float musicVolume, bool paused, Camera view, MicroscopeCamera rig, List<WorldSound> heard, bool neighbours)
        {
            var focus = rig.RenderedFocus;
            var here = RegionMap.At(Mathf.Repeat(focus.x, world.WorldSize), Mathf.Repeat(focus.z, world.WorldSize), world.WorldSize);
            float dark = VisualMotion.Night(world.DayTime), open = Mathf.Clamp01(volume) * (paused ? .12f : .65f);
            night.volume = volume <= 0 ? 0 : Mathf.MoveTowards(night.volume, open * dark, Time.unscaledDeltaTime * .35f);
            for (int i = 0; i < ambience.Length; i++) {
                float level = open * (1 - .45f * dark) * (i == (int)here ? 1 : 0);
                ambience[i].volume = volume <= 0 ? 0 : Mathf.MoveTowards(ambience[i].volume, level, Time.unscaledDeltaTime * .35f);
            }
            storm.volume = volume <= 0 ? 0 : Mathf.MoveTowards(storm.volume, open * world.Storminess, Time.unscaledDeltaTime * .35f);
            for (int kind = 0; kind < places.Length; kind++) {
                // Full in the middle of the place, silent at its edge and from high above.
                float near = 0;
                for (int i = 0; i < world.Places.Count; i++) {
                    var place = world.Places[i];
                    if ((int)place.Kind != kind) continue;
                    float dx = Observation.PeriodicDelta(place.X - focus.x, world.WorldSize), dz = Observation.PeriodicDelta(place.Z - focus.z, world.WorldSize);
                    near = Mathf.Max(near, (1 - Mathf.Sqrt(dx * dx + dz * dz) / NaturalPlaces.Radius) * world.Places.Presence(i, world.Tick, world.StepSeconds));
                }
                float level = open * Mathf.Clamp01(near * 2) / (1 + rig.Distance * .04f);
                places[kind].volume = volume <= 0 ? 0 : Mathf.MoveTowards(places[kind].volume, level, Time.unscaledDeltaTime * .35f);
            }
            if (neighbours && !paused && volume > 0) foreach (var sound in heard) if (sound.CellId != selected) Speak(sound, volume, view, rig);
            heard.Clear();
            music.volume = Mathf.Clamp01(musicVolume) * (paused ? .45f : 1f);
            effects.volume = Mathf.Clamp01(volume);
            if (selected != lastSelected) { if (selected != 0) effects.PlayOneShot(click,.18f); lastSelected = selected; wasDefending=wasBoosting=false; }
            if (world.Tick == lastTick || paused) return;
            if (world.Tick < lastTick) { lastEvent = NaturalEvent.None; nextFood=nextBite=nextHurt=nextDanger=nextBrace=nextBoost=0; wasDefending=wasBoosting=false; }
            lastTick = world.Tick;
            if (world.ActiveEvent != lastEvent) { if (world.ActiveEvent != NaturalEvent.None) effects.PlayOneShot(climate,.5f); lastEvent = world.ActiveEvent; }
            if (!Observation.TryFind(world,selected,out var c)) return;
            float now = Time.unscaledTime;
            if (c.AttackLastStep > 0 && now >= nextBite) { effects.PlayOneShot(bite,.32f); nextBite = now+.45f; }
            if (c.DamageLastStep > 0 && now >= nextHurt) { effects.PlayOneShot(hurt,.3f); nextHurt = now+.7f; }
            if (c.FoodLastStep > 0 && now >= nextFood) { effects.PlayOneShot(feeding,.18f); nextFood = now+1.4f; }
            if (c.Defending&&!wasDefending&&now>=nextBrace) { effects.PlayOneShot(brace,.25f); nextBrace=now+1.2f; }
            if (c.Boosting&&!wasBoosting&&now>=nextBoost) { effects.PlayOneShot(boost,.16f); nextBoost=now+1.2f; }
            wasDefending=c.Defending; wasBoosting=c.Boosting;
            if (world.LastDivisionParentId == selected && world.LastDivisionTick == world.Tick) effects.PlayOneShot(division,.45f);
            if (c.Energy < Biology.Capacity(c.Genes)*.15f && now >= nextDanger) { effects.PlayOneShot(warning,.25f); nextDanger = now+7; }
        }
        // Heard from its place on the screen: panned, quieter from afar, and lower for a bigger cell.
        void Speak(in WorldSound sound, float volume, Camera view, MicroscopeCamera rig)
        {
            float now = Time.unscaledTime;
            if (now < nextVoice) return;
            var source = voices[voice];
            if (source.isPlaying) return;
            var place = view.WorldToViewportPoint(rig.NearestImage(new Vector3(sound.X, .5f, sound.Z)));
            if (place.z <= 0 || place.x < -.1f || place.x > 1.1f || place.y < -.1f || place.y > 1.1f) return;
            nextVoice = now + VoiceGap; voice = (voice + 1) % voices.Length;
            source.panStereo = Mathf.Clamp((place.x - .5f) * 1.5f, -.8f, .8f);
            source.pitch = Mathf.Clamp(1.25f / Mathf.Sqrt(Mathf.Max(.2f, sound.Size)), .6f, 1.7f) * (.94f + sound.CellId % 7 * .02f);
            source.clip = sound.Kind == PuffKind.Birth ? birth : sound.Kind == PuffKind.Bite ? nibble : death;
            source.volume = Mathf.Clamp01(volume) * (sound.Kind == PuffKind.Death ? .17f : .22f) / (1 + rig.Distance * .09f);
            source.Play();
        }
        public void Dispose()
        {
            foreach (var source in ambience) UnityEngine.Object.Destroy(source.clip);
            UnityEngine.Object.Destroy(night.clip); UnityEngine.Object.Destroy(storm.clip);
            foreach (var source in places) UnityEngine.Object.Destroy(source.clip);
            UnityEngine.Object.Destroy(root);
            foreach (var clip in new[] {birth,nibble,death,feeding,division,bite,hurt,warning,climate,click,brace,boost}) UnityEngine.Object.Destroy(clip);
        }
    }
}
