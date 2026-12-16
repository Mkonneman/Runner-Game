using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game.Screens
{
    /// <summary>
    /// Hold to confirm (buying, wiping your save): a shade fills the button left to right while it's held,
    /// slides back down if you let go early, and fires once when it's full
    /// </summary>
    public sealed class HoldConfirm
    {
        private readonly float _time;  // seconds to fill
        public bool Holding { get; private set; }
        public float Fill { get; private set; }

        public HoldConfirm(float time) => _time = time;

        // A fresh press on the button starts it (a press carried over from another screen never does)
        public void Start() => Holding = true;

        // held = still pressing on the same thing. True once, the frame it fills, then it needs a new press
        public bool Update(bool held, float dt)
        {
            Holding &= held;
            Fill = Holding ? MathF.Min(1, Fill + dt / _time) : MathF.Max(0, Fill - dt / _time * 3);  // drains back 3x faster than it fills
            if (Fill < 1) return false;
            Holding = false; Fill = 0;
            return true;
        }

        // The shade over a button, inside its stone border (squashes with it)
        public void Draw(SpriteBatch sb, Texture2D pixel, Rectangle button, Color color, float alpha)
        {
            if (Fill <= 0) return;
            var r = MenuButton.Inside(new Rectangle(button.X + 7, button.Y + 7, button.Width - 14, button.Height - 14));
            int w = (int)(r.Width * Fill);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, w, r.Height), color * 0.4f * alpha);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, w, 2), Color.White * 0.35f * alpha);  // shine along the top
            Hud.Glow(sb, new Vector2(r.X + w, r.Center.Y), new Vector2(18, r.Height * 1.4f), Color.Lerp(color, Color.White, 0.5f) * 0.8f * alpha);
            sb.Draw(pixel, new Rectangle(r.X + w - 2, r.Y, 2, r.Height), Color.Lerp(color, Color.White, 0.6f) * 0.9f * alpha);  // bright front edge
        }
    }
}
