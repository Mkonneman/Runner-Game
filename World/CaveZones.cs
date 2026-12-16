using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Story: each cave is its own run picked on the map (blue, ember, moss, then the void), with a boss at the end
    /// Endless: the colors keep cycling, no boss
    /// </summary>
    public static class CaveZones
    {
        public const float ZoneLength = 100f;  // seconds in each zone before it starts fading

        // Checkpoint in the picked cave Play starts from (0 = the cave, then the boss / hallway), set on the map or by reaching one
        public static int Checkpoint;

        // ---- Story progress, picked on the map
        public const int Caves = 4, VoidCave = 3, VoidZone = 6;  // blue, ember, moss, then the void (the golem's)
        public static int Story;                                  // the cave Play starts
        public static int[] Reached = new int[Caves];             // furthest checkpoint reached in each cave (0 = its start)
        public static bool[] Beaten = new bool[Caves];            // its boss is down
        public static bool Unlocked(int cave) => cave == 0 || Beaten[cave - 1];
        public static readonly string[][] Stops = { new[] { "Cave", "Bat" }, new[] { "Cave", "Dragon" }, new[] { "Cave", "Plant" }, new[] { "Cave", "Hallway", "Golem" } };
        public static readonly string[] Bosses = { "Ice Bat", "Ember Dragon", "Moss Plant", "Stone Golem" };
        public static int StoryZone => Story == VoidCave ? VoidZone : Story;
        public static bool AllOpen() { for (int c = 0; c < Caves; c++) if (!Unlocked(c) || Reached[c] < Stops[c].Length - 1) return false; return true; }  // every spot on the map

        // Ran past a checkpoint: Play Again and the map start here now (testing starts don't count)
        public static void Reach(int stop)
        {
            if (Settings.TestStart != 0) return;
            Checkpoint = stop;
            Reached[Story] = Math.Max(Reached[Story], stop);
            if (AllOpen()) Achievements.Unlock("cartographer");
        }

        // Hue shift in degrees, the color it gets pulled toward, and how hard it gets pulled
        private static readonly (float Shift, Color Target, float Mix)[] Zones =
        {
            (0f, Color.White, 0f),                    // blue (the art as is)
            (175f, new Color(255, 140, 40), 0.5f),    // orange
            (-95f, new Color(110, 255, 120), 0.4f),   // green
            // Endless only, each plays like the story cave at the same spot (amethyst = blue, crimson = ember, gold = moss)
            (55f, new Color(190, 110, 255), 0.45f),   // amethyst
            (140f, new Color(255, 70, 70), 0.5f),     // crimson
            (-160f, new Color(255, 210, 80), 0.5f),   // gold
            (250f, new Color(120, 60, 190), 0.75f),   // the void, story only (near black stone, purple light)
        };

        public const int StoryCount = 3;  // the normal run is blue, ember, moss, then the golem
        public static bool Endless;       // set by the title's Endless button, Play Again keeps it
        public static int Count => Endless ? 6 : StoryCount;  // endless cycles the first 6 colors, never the void
        public static int Kind(int zone) => zone == VoidZone ? 3 : zone % StoryCount;  // which story cave's hazards / music a zone uses (3 = void)
        public static bool Has(int zone, int kind) => Kind(zone) == kind || Kind(zone) == 3;  // the void has every cave's hazards

        // For the progress bar at the top
        public static readonly Color[] BarColors = { new(80, 140, 255), new(255, 140, 40), new(110, 230, 120), new(180, 110, 255), new(255, 70, 70), new(255, 210, 80), new(150, 80, 230) };
        public static readonly string[] Names = { "Blue Cave", "Ember Cave", "Moss Cave", "Amethyst Cave", "Crimson Cave", "Gold Cave", "The Void" };

        /// <summary>
        /// Which zone you're in, which one it's fading to, and how far along the fade is (0 to 1)
        /// </summary>
        public static (int From, int To, float Blend) At(float time)
        {
            if (!Endless) return (StoryZone, StoryZone, 0f);  // story: one cave per run
            int zone = (int)(time / ZoneLength);
            return (zone % Count, (zone + 1) % Count, 0f);  // loops every color forever, hard swap at the line (the rock wall sweeping past hides it)
        }

        // Recolored copies get made once and reused every run
        private static readonly Dictionary<(Texture2D, Color), Texture2D[]> Cache = new();

        /// <summary>
        /// One copy of the texture per zone (tint multiplies the art first, like the blue on the spikes)
        /// </summary>
        public static Texture2D[] Recolor(Texture2D texture, Color? tint = null)
        {
            var key = (texture, tint ?? Color.White);
            if (Cache.TryGetValue(key, out var done)) return done;

            var source = new Color[texture.Width * texture.Height];
            texture.GetData(source);
            var versions = new Texture2D[Zones.Length];
            var pixels = new Color[Zones.Length][];
            var t = tint ?? Color.White;
            System.Threading.Tasks.Parallel.For(0, Zones.Length, z =>  // each zone's shading is plain math, so they all run at once
            {
                var p = pixels[z] = new Color[source.Length];
                for (int i = 0; i < source.Length; i++) p[i] = Shade(source[i], t, Zones[z]);
            });
            for (int z = 0; z < Zones.Length; z++)  // the textures get made back on the main thread, the graphics card wants that
            {
                versions[z] = new Texture2D(texture.GraphicsDevice, texture.Width, texture.Height);
                versions[z].SetData(pixels[z]);
            }
            Cache[key] = versions;
            return versions;
        }

        // Just one zone's copy (the golem's lair only ever wears the void, making all 7 big copies stalled its first load)
        private static readonly Dictionary<(Texture2D, int), Texture2D> OneCache = new();
        public static Texture2D RecolorOne(Texture2D texture, int zone)
        {
            if (OneCache.TryGetValue((texture, zone), out var done)) return done;
            int w = texture.Width;
            var p = new Color[w * texture.Height];
            texture.GetData(p);
            System.Threading.Tasks.Parallel.For(0, texture.Height, y => { for (int i = y * w; i < (y + 1) * w; i++) p[i] = Shade(p[i], Color.White, Zones[zone]); });  // a row per job
            var copy = new Texture2D(texture.GraphicsDevice, w, texture.Height);
            copy.SetData(p);
            return OneCache[(texture, zone)] = copy;
        }

        // The pixels are premultiplied, so undo that, shift the hue, pull toward the zone color, then premultiply again
        private static Color Shade(Color c, Color tint, (float Shift, Color Target, float Mix) zone)
        {
            if (c.A == 0) return Color.Transparent;
            float a = c.A / 255f;
            float r = c.R / 255f / a * tint.R / 255f, g = c.G / 255f / a * tint.G / 255f, b = c.B / 255f / a * tint.B / 255f;

            if (zone.Mix > 0)
            {
                float lum = 0.3f * r + 0.59f * g + 0.11f * b;
                (r, g, b) = ShiftHue(r, g, b, zone.Shift);
                r += (MathF.Min(1, lum * 2.2f * zone.Target.R / 255f) - r) * zone.Mix;
                g += (MathF.Min(1, lum * 2.2f * zone.Target.G / 255f) - g) * zone.Mix;
                b += (MathF.Min(1, lum * 2.2f * zone.Target.B / 255f) - b) * zone.Mix;
            }
            return new Color(r * a, g * a, b * a, a);
        }

        // Plain rgb -> hsv -> rgb with the hue spun around
        private static (float, float, float) ShiftHue(float r, float g, float b, float degrees)
        {
            float max = MathF.Max(r, MathF.Max(g, b)), min = MathF.Min(r, MathF.Min(g, b)), delta = max - min;
            if (delta < 0.0001f) return (r, g, b);  // grays have no hue to shift
            float h = max == r ? (g - b) / delta % 6 : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
            h = ((h * 60 + degrees) % 360 + 360) % 360 / 60;
            float s = delta / max, v = max;
            float f = h - MathF.Floor(h), p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            return ((int)h % 6) switch
            {
                0 => (v, t, p),
                1 => (q, v, p),
                2 => (p, v, t),
                3 => (p, q, v),
                4 => (t, p, v),
                _ => (v, p, q),
            };
        }
    }
}
