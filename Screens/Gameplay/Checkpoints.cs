using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game.Screens
{
    // Checkpoint flags: a bare pole just inside each new story cave. Run past it and a flag in the cave's color
    // shoots up it, Play Again then starts you right next to it
    public partial class GameplayScreen
    {
        private const float FlagAhead = 740f, RaiseTime = 0.6f, CueTime = 1.6f;  // pole stands about a second past where the sweep wall clears
        private const int PoleH = 96, ClothW = 34, ClothH = 22;
        private float _flagUp = -1, _flagT;  // raise timer for the one you just passed (-1 = none), wave clock
        private int _flagZone;

        private static bool HasFlag(int z) => !CaveZones.Endless && z >= 1 && z < CaveZones.StoryCount;
        private float FlagX(int z) => ZoneFloor(z) + FlagAhead - FloorScroll;  // on screen

        // Play Again from a checkpoint: start with the pole just behind him, flag already up
        private void StartAtCheckpoint()
        {
            int c = CaveZones.Checkpoint;
            if (Settings.TestStart != 0 || Settings.CaveEnd || !HasFlag(c)) return;
            _scrollTime = ClockAt((ZoneFloor(c) + FlagAhead - _runner.Position.X + 40) / SpikeSpeed);
        }

        private void UpdateFlags(float dt)
        {
            _flagT += dt;
            if (_flagUp >= 0) _flagUp += dt;
            for (int z = CaveZones.Checkpoint + 1; HasFlag(z); z++)
            {
                if (FlagX(z) > _runner.Position.X) break;
                CaveZones.Checkpoint = z; _flagZone = z; _flagUp = 0;
                _fx.Play(SpriteFx.Kind.LevelUp, new Vector2(FlagX(z), _runner.GroundY), 1.2f);
                Sfx.Play("heal", 0.5f);
            }
        }

        private void DrawFlags()
        {
            var sb = ScreenManager.SpriteBatch;
            float ground = _runner.GroundY, a = TransitionAlpha;
            for (int z = 1; HasFlag(z); z++)
            {
                float x = FlagX(z);
                if (x < -60 || x > ScreenManager.GraphicsDevice.Viewport.Width + 60) continue;
                int px = (int)x, top = (int)ground - PoleH;
                sb.Draw(_pixel, new Rectangle(px - 2, top, 4, PoleH + 2), new Color(60, 60, 72) * a);   // pole
                sb.Draw(_pixel, new Rectangle(px - 1, top, 1, PoleH + 2), new Color(150, 150, 165) * a); // shine
                sb.Draw(_pixel, new Rectangle(px - 3, top - 5, 6, 6), new Color(255, 200, 60) * a);     // knob
                if (z > CaveZones.Checkpoint) continue;  // not reached yet, just a pole

                // Shoots up the pole (eases out), then waves
                float up = z == _flagZone && _flagUp >= 0 ? MathHelper.Clamp(_flagUp / RaiseTime, 0, 1) : 1;
                up = 1 - (1 - up) * (1 - up) * (1 - up);
                float clothTop = MathHelper.Lerp(ground - ClothH - 4, top + 2, up);
                var color = CaveZones.BarColors[z];
                for (int col = 0; col < ClothW; col += 2)
                {
                    float wave = MathF.Sin(_flagT * 9f - col * 0.35f) * 2.5f * col / ClothW;  // loose end flaps more
                    var shade = Color.Lerp(color, Color.Black, 0.25f + 0.2f * MathF.Sin(_flagT * 9f - col * 0.35f));
                    sb.Draw(_pixel, new Rectangle(px + 2 + col, (int)(clothTop + wave), 2, ClothH), shade * a);
                }
                sb.Draw(_pixel, new Rectangle(px + 2 + ClothW / 2 - 3, (int)clothTop + ClothH / 2 - 3, 6, 6), Color.White * 0.85f * a);  // lil gem on it

                // CHECKPOINT! pops above it for a moment
                if (z != _flagZone || _flagUp < 0 || _flagUp > CueTime) continue;
                float t = _flagUp, pop = MathHelper.Clamp(t / 0.25f, 0, 1), u = pop - 1;
                float scale = 0.42f * (1 + 2.7f * u * u * u + 1.7f * u * u), fade = MathHelper.Clamp((CueTime - t) / 0.4f, 0, 1);
                var font = ScreenManager.TitleFont;
                const string Text = "CHECKPOINT!";
                var at = new Vector2(px + ClothW / 2, top - 22 - t * 10);
                var origin = font.MeasureString(Text) / 2;
                sb.DrawString(font, Text, at + new Vector2(2), Color.Black * fade * a, 0f, origin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, Text, at, Color.Lerp(Color.Yellow, Color.White, 0.5f + 0.5f * MathF.Sin(t * 20)) * fade * a, 0f, origin, scale, SpriteEffects.None, 0f);
            }
        }
    }
}
