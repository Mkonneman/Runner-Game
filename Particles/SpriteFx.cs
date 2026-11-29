using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// Plays the hand drawn effect sheets (Content/Images/Fx) once each, or holds a looping one (the bubble).
    /// Floor ones draw in the back layer (behind him and the rocks), hits and booms in the front layer
    /// </summary>
    public class SpriteFx
    {
        public enum Kind { Debris, Spike, Dust, Hit, Boom, SparkSmall, SparkMedium, Critical, Ice, Charge, Heal, Bubble, ShieldBreak, LevelUp, IceWave, PitIce, TeleportOut, TeleportIn, Tornado }

        private const float Fps = 15f;  // the AW pack is drawn for 15fps (speed scales from this)
        // Origin -1 = middle of the frame
        private static readonly (string File, int W, bool Back, int Ox, int Oy)[] Sheets =
        {
            ("rock_debris", 68, true, 34, 61), ("rock_spike", 66, true, 33, 79), ("dust_land", 48, true, 24, 19), ("rock_hit", 48, false, -1, -1),
            ("boom_small", 36, false, -1, -1), ("spark_small", 24, false, -1, -1), ("spark_medium", 40, false, -1, -1), ("hit_critical", 56, false, -1, -1),
            ("ice_impact", 56, false, -1, -1), ("golem_charge", 48, false, -1, -1), ("heal_aura", 60, true, 30, 55), ("shield_bubble", 40, false, -1, -1),
            ("shield_break", 48, false, -1, -1), ("level_up", 44, true, 22, 94), ("ice_wave", 96, true, 11, 78),  // ice wave starts at x 11 and grows right
            ("pit_ice", 96, true, 49, 83), ("teleport_out", 38, false, 19, 56), ("teleport_in", 38, false, 19, 56),
            ("tornado", 72, false, 33, 79),
        };
        private readonly Texture2D[] _sheets = new Texture2D[Sheets.Length];
        private readonly List<(Kind K, Vector2 Pos, float Age, float Scale, Color Tint, bool Flip, float Speed, Func<Vector2> Follow, float Rot, float Tall)> _live = new();

        public void Load(ContentManager content)
        {
            for (int i = 0; i < Sheets.Length; i++) _sheets[i] = content.Load<Texture2D>("Images/Fx/" + Sheets[i].File);
        }

        // speed 2 = plays twice as fast, follow = sticks to something that moves (him, the golem's eye)
        public void Play(Kind kind, Vector2 at, float scale = 1f, Color? tint = null, bool flip = false, float speed = 1f, Func<Vector2> follow = null, float rotation = 0f, float tall = 1f) =>
            _live.Add((kind, follow?.Invoke() ?? at, 0f, scale, tint ?? Color.White, flip, speed, follow, rotation, tall));

        // The floor moved under them (cave scroll, arena camera push)
        public void Shift(float dx)
        {
            for (int i = 0; i < _live.Count; i++) if (_live[i].Follow == null) _live[i] = _live[i] with { Pos = _live[i].Pos + new Vector2(dx, 0) };
        }

        public void Update(float dt)
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var f = _live[i];
                f.Age += dt * f.Speed * (f.K == Kind.IceWave && f.Age * Fps >= 11 ? 1.8f : 1f);  // shockwave ice: grown in, then it melts away quick behind the front
                if (f.Follow != null) f.Pos = f.Follow();
                if ((int)(f.Age * Fps) >= Frames(f.K)) _live.RemoveAt(i);
                else _live[i] = f;
            }
        }

        private int Frames(Kind k) => _sheets[(int)k].Width / Sheets[(int)k].W;

        // back = the floor layer (drawn before him), otherwise the front layer
        public void Draw(SpriteBatch spriteBatch, float alpha, bool back)
        {
            foreach (var f in _live)
                if (Sheets[(int)f.K].Back == back) DrawFrame(spriteBatch, f.K, (int)(f.Age * Fps), f.Pos, f.Scale, f.Tint * alpha, f.Flip, f.Rot, f.Tall);
        }

        // A looping one held in place (frame from the clock), the bubble shield uses this
        public void DrawLoop(SpriteBatch spriteBatch, Kind kind, Vector2 at, float scale, Color color, float time) =>
            DrawFrame(spriteBatch, kind, (int)(time * Fps) % Frames(kind), at, scale, color, false);

        private void DrawFrame(SpriteBatch spriteBatch, Kind k, int frame, Vector2 at, float scale, Color color, bool flip, float rotation = 0f, float tall = 1f)
        {
            var tex = _sheets[(int)k];
            var s = Sheets[(int)k];
            int w = s.W, h = tex.Height;
            float ox = s.Ox < 0 ? w / 2f : s.Ox, oy = s.Oy < 0 ? h / 2f : s.Oy;
            if (flip) ox = w - 1 - ox;  // the flip mirrors inside the frame, so mirror the anchor too
            spriteBatch.Draw(tex, at, new Rectangle(frame * w, 0, w, h), color, rotation, new Vector2(ox, oy), new Vector2(scale, scale * tall), flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }
}
