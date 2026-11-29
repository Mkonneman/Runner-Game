using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// The area a hammer / pick / quake swing covers: a slice of an oval from straight up over his head to where the swing ends,
    /// out the way he faces. The hit checks and the smash ring both use this so what you see is what hits
    /// </summary>
    public readonly struct Swing
    {
        public const float Start = -MathHelper.PiOver2;  // straight up
        public readonly Vector2 Center;
        public readonly float Rx, Ry, End;
        public readonly int Facing;

        // toFloor = how far below the center his feet are (the quake slams all the way down to them)
        public Swing(ItemId? weapon, Vector2 center, float reach, float toFloor, int facing = 1)
        {
            Center = center; Facing = facing;
            bool quake = weapon == ItemId.QuakeHammer;
            Rx = quake ? reach * 1.3f : reach;
            Ry = quake ? MathHelper.Clamp(toFloor, 40, 140) : reach;
            End = Start + MathHelper.Pi * (quake ? 1f : 0.85f);  // quake is a full 180 down to the floor, the rest stop a bit short
        }

        public Vector2 At(float angle) => Center + new Vector2(Facing * MathF.Cos(angle) * Rx, MathF.Sin(angle) * Ry);

        // Does something at p with this much size (radius) get hit
        public bool Hits(Vector2 p, float pad = 0)
        {
            var d = p - Center;
            d.X *= Facing;
            float len = d.Length();
            if (len <= pad + 1) return true;
            float a = MathF.Atan2(d.Y, d.X), slack = MathF.Asin(MathF.Min(1, pad / len));  // big things poking into the slice from the side count
            if (a < Start - slack || a > End + slack) return false;
            float k = MathF.Sqrt(d.X * d.X / (Rx * Rx) + d.Y * d.Y / (Ry * Ry));
            return (k - 1) * len / k <= pad;  // how far past the oval edge it is, along the same line
        }

        // Same for a box: its closest point to the center (a lil pad so a spike right under the swing still counts)
        public bool Hits(float left, float top, float right, float bottom) =>
            Hits(new Vector2(MathHelper.Clamp(Center.X, left, right), MathHelper.Clamp(Center.Y, top, bottom)), 20);

        // Dotted outer edge of the slice (just the arc)
        public void Draw(SpriteBatch spriteBatch, Texture2D pixel, Color color)
        {
            void Dot(Vector2 p) => spriteBatch.Draw(pixel, new Rectangle((int)p.X - 1, (int)p.Y - 1, 2, 2), color);
            int steps = Math.Max(32, (int)((End - Start) * MathF.Max(Rx, Ry) / 3f));  // about 3px apart
            for (int i = 0; i <= steps; i++) Dot(At(Start + (End - Start) * i / steps));
        }
    }
}
