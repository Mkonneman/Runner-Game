using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Runner_Game.Screens
{
    // Paces the obstacles like a song: a stretch where things show up on their own, then a hand made combo,
    // then a short breather (just diamonds) before it starts again. Early combos are simple and spaced out,
    // later ones mix everything and come closer together. The spawners still do the placing, so Fits keeps every combo beatable
    public partial class GameplayScreen
    {
        private enum Ob { Spike, Wall, Rock, Laser, Crystal, Icicle, Vine, Mushroom, Arc, Diamonds }  // Arc = spike with diamonds arcing over it, Diamonds = a diamond pattern

        // Name, lowest difficulty it shows up at, which cave (-1 = any), then the steps (what, seconds after the last one showed up)
        private static readonly (string Name, float From, int Cave, (Ob What, float Gap)[] Steps)[] Combos =
        {
            ("Hop scotch",    0.00f, -1, new[] { (Ob.Spike, 0f), (Ob.Spike, 1.2f), (Ob.Spike, 1.2f) }),
            ("Rock rain",     0.00f, -1, new[] { (Ob.Rock, 0f), (Ob.Rock, 0.5f), (Ob.Rock, 0.5f) }),
            ("Look up",       0.05f, -1, new[] { (Ob.Spike, 0f), (Ob.Rock, 0.6f) }),
            ("Smash and hop", 0.06f, -1, new[] { (Ob.Wall, 0f), (Ob.Spike, 1.4f) }),
            ("Hop and smash", 0.10f, -1, new[] { (Ob.Spike, 0f), (Ob.Wall, 0.8f) }),
            ("Laser trap",    0.25f, -1, new[] { (Ob.Laser, 0f), (Ob.Spike, 0.5f) }),
            ("Crossfire",     0.45f, -1, new[] { (Ob.Laser, 0f), (Ob.Rock, 0.4f), (Ob.Rock, 0.4f) }),
            ("Gauntlet",      0.60f, -1, new[] { (Ob.Spike, 0f), (Ob.Wall, 1.0f), (Ob.Rock, 0.5f), (Ob.Spike, 1.2f) }),
            ("Treasure hop",  0.00f, -1, new[] { (Ob.Arc, 0f), (Ob.Arc, 1.3f) }),
            ("Payday",        0.00f, -1, new[] { (Ob.Diamonds, 0f), (Ob.Spike, 1.0f), (Ob.Diamonds, 0.8f) }),
            ("Rock and roll", 0.15f, -1, new[] { (Ob.Rock, 0f), (Ob.Arc, 0.6f), (Ob.Rock, 0.5f) }),
            ("Hailstorm",     0.35f, -1, new[] { (Ob.Rock, 0f), (Ob.Rock, 0.35f), (Ob.Rock, 0.35f), (Ob.Rock, 0.35f) }),
            ("Smash for cash",0.20f, -1, new[] { (Ob.Wall, 0f), (Ob.Diamonds, 0.5f), (Ob.Arc, 1.2f) }),
            ("Triple threat", 0.50f, -1, new[] { (Ob.Arc, 0f), (Ob.Wall, 1.0f), (Ob.Arc, 1.2f) }),
            // blue
            ("Icicle alley",  0.00f, 0, new[] { (Ob.Icicle, 0f), (Ob.Icicle, 0.9f), (Ob.Icicle, 0.9f) }),
            ("Cold feet",     0.05f, 0, new[] { (Ob.Spike, 0f), (Ob.Icicle, 0.6f) }),
            ("Frozen wall",   0.10f, 0, new[] { (Ob.Icicle, 0f), (Ob.Wall, 0.8f) }),
            ("Ice bridge",    0.15f, 0, new[] { (Ob.Icicle, 0f), (Ob.Arc, 0.7f), (Ob.Icicle, 0.8f) }),
            // orange
            ("Crystal maze",  0.00f, 1, new[] { (Ob.Crystal, 0f), (Ob.Spike, 1.0f), (Ob.Crystal, 1.0f) }),
            ("Shard storm",   0.00f, 1, new[] { (Ob.Crystal, 0f), (Ob.Rock, 0.5f), (Ob.Crystal, 0.9f) }),
            ("Crystal wall",  0.00f, 1, new[] { (Ob.Wall, 0f), (Ob.Crystal, 1.2f) }),
            ("Shard hop",     0.00f, 1, new[] { (Ob.Crystal, 0f), (Ob.Arc, 1.0f) }),
            ("Laser jackpot", 0.40f, 1, new[] { (Ob.Laser, 0f), (Ob.Diamonds, 0.3f), (Ob.Arc, 0.9f) }),
            // green
            ("Bounce house",  0.00f, 2, new[] { (Ob.Mushroom, 0f), (Ob.Spike, 1.4f), (Ob.Mushroom, 1.4f) }),
            ("Jungle gym",    0.00f, 2, new[] { (Ob.Mushroom, 0f), (Ob.Vine, 1.6f) }),
            ("Tangled",       0.00f, 2, new[] { (Ob.Vine, 0f), (Ob.Wall, 1.4f) }),
            ("Overgrown",     0.75f, 2, new[] { (Ob.Vine, 0f), (Ob.Spike, 1.0f), (Ob.Mushroom, 1.2f) }),
            ("Bounce bonus",  0.00f, 2, new[] { (Ob.Mushroom, 0f), (Ob.Arc, 1.5f) }),
            ("Vine and dine", 0.70f, 2, new[] { (Ob.Vine, 0f), (Ob.Diamonds, 1.2f), (Ob.Arc, 1.0f) }),
        };

        // World speed per cave: each cave speeds up as you go, the next one drops back a bit then climbs again.
        // Story (speed start -> end, difficulty start -> end): blue and ember climb hard, moss and the void climb gentler so neither turns into
        // a wall (moss used to hit 1.7 and the void sat at the very top the whole way). Endless steps up CaveStep a cave forever.
        // The cave clock is real time, so caves last the same no matter how fast it gets. Public for the logic tests
        private const float StartPace = 0.8f, CaveStep = 0.2f, CaveRamp = 0.5f;
        private static readonly (float Pace0, float Pace1, float Diff0, float Diff1)[] StoryRamp =
        {
            (0.8f, 1.3f, 0f, 0.33f),     // blue
            (1.0f, 1.5f, 0.33f, 0.67f),  // ember
            (1.2f, 1.5f, 0.55f, 0.8f),   // moss
            (1.3f, 1.6f, 0.65f, 0.9f),   // the void
        };
        // Which story cave the clock's in and how far through it (past the void's end it holds there)
        private static (int Cave, float F) StoryAt(float t)
        {
            float z = MathF.Max(0, t) / CaveZones.ZoneLength;
            int c = Math.Min((int)z, StoryRamp.Length - 1);
            return (c, MathF.Min(1, z - c));
        }
        public static float StoryDifficulty(float t) { var (c, f) = StoryAt(t); return MathHelper.Lerp(StoryRamp[c].Diff0, StoryRamp[c].Diff1, f); }
        public static float PaceAt(float t)
        {
            if (!CaveZones.Endless) { var (c, f) = StoryAt(t); return MathHelper.Lerp(StoryRamp[c].Pace0, StoryRamp[c].Pace1, f); }
            float z = MathF.Max(0, t) / CaveZones.ZoneLength; int k = (int)z;
            return StartPace + CaveStep * k + CaveRamp * (z - k);
        }
        private float Pace => PaceAt(_scrollTime);

        // How far the floor has gone (in SpikeSpeed seconds) after t seconds on the clock: the area under the pace
        public static float Travelled(float t)
        {
            float Z = CaveZones.ZoneLength;
            t = MathF.Max(0, t);
            if (!CaveZones.Endless)  // every finished cave (its average speed), then the part of this one (the void runs on at its end speed)
            {
                float d = 0;
                for (int c = 0; c < StoryRamp.Length; c++)
                {
                    var (p0, p1, _, _) = StoryRamp[c];
                    float f = c == StoryRamp.Length - 1 ? t / Z - c : MathF.Min(1, t / Z - c);
                    if (f <= 0) break;
                    d += Z * (f <= 1 ? p0 * f + (p1 - p0) / 2 * f * f : (p0 + p1) / 2 + (f - 1) * p1);
                }
                return d;
            }
            float z = t / Z; int k = (int)z; float g = z - k;
            float whole = Z * (k * (StartPace + CaveRamp / 2) + CaveStep * k * (k - 1) / 2);  // every finished cave
            return whole + Z * ((StartPace + CaveStep * k) * g + CaveRamp / 2 * g * g);
        }
        // The other way: the clock time when the floor reaches distance d
        public static float ClockAt(float d)
        {
            float Z = CaveZones.ZoneLength;
            d = MathF.Max(0, d);
            if (!CaveZones.Endless)
                for (int c = 0; c < StoryRamp.Length; c++)
                {
                    var (p0, p1, _, _) = StoryRamp[c];
                    float whole = Z * (p0 + p1) / 2, r = p1 - p0, u = d / Z;
                    if (d >= whole && c < StoryRamp.Length - 1) { d -= whole; continue; }
                    if (d >= whole) return (c + 1) * Z + (d - whole) / p1;  // past the void's end, at its end speed
                    return (c + (r > 0 ? (-p0 + MathF.Sqrt(p0 * p0 + 2 * r * u)) / r : u / p0)) * Z;  // solves p0*f + r/2*f^2 = u
                }
            int k = 0;
            while (Travelled((k + 1) * Z) <= d) k++;
            float q0 = StartPace + CaveStep * k, v = (d - Travelled(k * Z)) / Z;
            return (k + (-q0 + MathF.Sqrt(q0 * q0 + 2 * CaveRamp * v)) / CaveRamp) * Z;  // solves q0*f + CaveRamp/2*f^2 = v
        }
        // FloorScroll at the start of cave k (where its wall sweeps by)
        private float ZoneFloor(int k) => SpikeSpeed * Travelled(k * CaveZones.ZoneLength);

        private int _combo = -1, _lastCombo = -1, _step;
        private float _freeLeft = 8f;      // free play before the next combo (combos are the main thing, free play is the filler)
        private bool _arcNext;             // the spike spawner lays a diamond arc over the next spike
        private float _breather;           // calm after a combo, only diamonds
        private float _gapLeft, _stepTimeout;
        private int _spawns, _spawnsAtAsk; // every obstacle that shows up counts, so a step knows its thing arrived
        private bool? _forceWall;          // the spike spawner makes a wall (true) or a spike (false) for a combo
        private bool _swingHold;           // the vine swing pit is coming, it gets the screen to itself

        private void Direct(float dt)
        {
            _forceWall = null; _arcNext = false;
            if (Settings.OnlySpawn != Settings.Obstacle.Off || _endPhase != 0 || _swingHold || SweepQuiet) { _combo = -1; return; }

            if (_combo < 0)
            {
                if (_breather > 0) { _breather -= dt; Steer(null); return; }
                if ((_freeLeft -= dt) > 0) return;  // spawners run on their own timers
                PickCombo();
                if (_combo < 0) { _freeLeft = 2f; return; }
            }

            var (what, _) = Combos[_combo].Steps[_step];
            if (_gapLeft > 0)
            {
                Steer(null);
                if ((_gapLeft -= dt) <= 0) { _spawnsAtAsk = _spawns; _stepTimeout = 3f; }
                return;
            }
            if (_spawns > _spawnsAtAsk || (_stepTimeout -= dt) <= 0) { NextStep(); return; }  // it showed up (or couldn't fit for a while, skip it)
            Steer(what);
        }

        private void PickCombo()
        {
            int cave = CaveZones.Kind(CaveZones.At(_scrollTime).From);
            var options = new List<int>();
            for (int i = 0; i < Combos.Length; i++)
            {
                var c = Combos[i];
                if (i == _lastCombo || c.From > Difficulty || (c.Cave >= 0 && c.Cave != cave && cave != 3)) continue;  // the void gets every cave's combos
                if (cave is not (1 or 3) && !Shop.IsEquipped(ItemId.MirrorHelm) && Array.Exists(c.Steps, s => s.What == Ob.Laser)) continue;  // lasers are ember cave only
                options.Add(i);
                if (c.Cave >= 0) options.Add(i);  // the cave's own combos come up more
            }
            if (options.Count == 0) return;
            _combo = _lastCombo = options[RandomHelper.Next(0, options.Count - 1)];
            _step = 0; _gapLeft = 0.01f;
        }

        private void NextStep()
        {
            var steps = Combos[_combo].Steps;
            if (++_step < steps.Length) { _gapLeft = steps[_step].Gap * MathHelper.Lerp(1.25f, 0.8f, Difficulty) * RandomHelper.NextFloat(0.85f, 1.15f); return; }  // tighter later on, never quite the same twice
            _combo = -1;
            _breather = MathHelper.Lerp(3f, 1.2f, Difficulty);
            _freeLeft = RandomHelper.NextFloat(MathHelper.Lerp(4f, 1.5f, Difficulty), MathHelper.Lerp(6f, 2.5f, Difficulty));  // short filler, back to combos soon
        }

        // Holds every spawner except the one the combo wants right now (null = hold them all)
        private void Steer(Ob? want)
        {
            float Hold(float t, bool on) => on ? MathF.Min(t, 0f) : MathF.Max(t, 1f);
            _spawnTimer = want == Ob.Rock ? SpawnInterval : 0;
            _spikeTimer = Hold(_spikeTimer, want is Ob.Spike or Ob.Wall or Ob.Arc);
            _laserTimer = Hold(_laserTimer, want == Ob.Laser);
            _gemTimer = Hold(_gemTimer, want == Ob.Crystal);
            _iceTimer = Hold(_iceTimer, want == Ob.Icicle);
            _vineTimer = Hold(_vineTimer, want == Ob.Vine);
            _mushTimer = Hold(_mushTimer, want == Ob.Mushroom);
            _forceWall = want == Ob.Wall ? true : want is Ob.Spike or Ob.Arc ? false : null;
            _arcNext = want == Ob.Arc;
            if (want == Ob.Diamonds) _diamondTimer = MathF.Min(_diamondTimer, 0f);
            else if (want != null) _diamondTimer = MathF.Max(_diamondTimer, 1f);  // free diamonds would count as the step showing up
        }
    }
}
