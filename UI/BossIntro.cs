using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Runner_Game
{
    /// <summary>
    /// The start of a boss fight: black bars slide in while the camera pushes in on the boss and the rest of the HUD fades out.
    /// Its name comes in letter by letter next to it (each boss its own way) and slams down (ring of bars, a shine across it), then its health bar opens
    /// under the name and fills (a lighter lead runs ahead, the fill flows after it, then the bar boings). Each boss makes its own entrance meanwhile, the golem drops out of the sky.
    /// When it lets go the name breaks up into bits, the bar flies up to its spot and the camera pulls back out.
    /// Phase two plays it again with no name, just the bar refilling next to him
    /// </summary>
    public class BossIntro
    {
        // fire (dragon): flies in and burns. frost (bat): blown in on a cold wind, crumbles to black dust. roots (plant): pushed up out of the
        // ground on roots, withers into falling leaves. stone (golem): his eye laser carves it, it crumbles into rocks
        public enum Look { Fire, Frost, Roots, Stone }
        private static readonly Color FrostWhite = new(225, 245, 255), FrostBlue = new(150, 215, 255), Dust = new(14, 14, 20);
        private static readonly Color Rock = new(128, 124, 120), RockDark = new(62, 60, 58), StoneFace = new(196, 192, 184);
        private const float RootFly = 0.4f, StoneStart = 0.65f, StoneCarve = 0.15f;  // roots take 0.4s to push a letter up. the golem's laser starts once he's landed, each letter cools 0.15s
        private static readonly Vector2 Gust = new(Game1.VirtualWidth + 40, -50);  // frost: the cold wind blows in from off the top right
        private const float FrostFly = 0.42f;  // frost letters ride the wind a bit longer than fire ones fly
        public const float Slide = 0.48f, Hold = 2f;  // bars and zoom slide in this fast, then it holds 2s (once the name's all in, if there is one) and lets go
        private const float Bars = 34f, Push = 0.3f;          // 34px letterbox (past the ceiling), 30% zoom
        private const float Pop = 0.3f, Fill = 0.9f, Lag = 0.2f;  // health bar pops open, then fills over 0.9s, the real fill trailing its lead by 0.2s
        public const float FallAt = 0.2f, Land = 0.55f, SkyHigh = 900f;  // golem: drops out of the sky and hits the floor at 0.55s
        private const float LetterStart = 0.3f, LetterTime = 0.28f, Melt = 0.5f;  // letters fly in, each takes 0.28s, and break up over 0.5s at the end
        private const float BarH = 14f, CardMax = 340f;
        public static readonly Color Cream = new(255, 244, 214);

        private float _t = -1;  // -1 = hasn't started
        private string _name;   // null = phase two, just the bar
        private Color _color;
        private SpriteFont _font;
        private Vector2 _focus; // where the camera pushes in (where the boss ends up)
        private Vector2 _to;    // where on screen that spot slides to as it pushes in (the golem gets pulled toward the middle)
        private float _push;
        private Vector2 _card;  // middle of the name on screen, beside the boss
        private float _cardW, _scale, _stagger, _barAt, _landAt, _release;
        private int _side;      // -1 = the card's left of the boss, 1 = right (the letters come out from his side)
        private Look _look;
        private Vector2 _eye;   // the golem's eye crystal on screen once it's pushed in (where his laser comes from)

        public bool Started => _t >= 0;
        public bool Released => _t >= _release;  // boss wakes, fight's on
        public bool JustLanded { get; private set; }  // the golem hit the floor this frame
        public bool JustSlammed { get; private set; } // the name's last letter landed this frame
        // How high the golem still is, way up out of sight till the intro then falling faster and faster
        public float Sky => _t < FallAt ? SkyHigh : _t < Land ? SkyHigh * (1 - MathF.Pow((_t - FallAt) / (Land - FallAt), 2)) : 0;

        // focus = where the boss ends up after its entrance, name = null for just the bar (phase two)
        // push = how far it zooms in, to = where on screen the boss slides to (null = stays put)
        public void Start(SpriteFont font, string name, Color color, Vector2 focus, float push = Push, Vector2? to = null, Look look = Look.Fire)
        {
            _t = 0; _font = font; _name = name; _color = color; _focus = focus; _push = push; _to = to ?? focus; _look = look;
            var boss = Vector2.Transform(_focus, ZoomAt(1));  // where he sits on screen once it's pushed in
            _eye = Vector2.Transform(_focus - new Vector2(0, 14 * Golem.Scale), ZoomAt(1));  // 14 art px up from his middle
            _side = boss.X > Game1.VirtualWidth / 2 ? -1 : 1;  // the side with more room
            float textW = name == null ? 0 : font.MeasureString(name).X;
            _scale = name == null ? 0 : MathF.Min(0.8f, CardMax / textW);
            _cardW = MathHelper.Clamp(textW * _scale, 240, CardMax);
            float room = _side < 0 ? boss.X : Game1.VirtualWidth - boss.X;
            _card = new Vector2(MathHelper.Clamp(_side < 0 ? room / 2 : boss.X + room / 2, _cardW / 2 + 24, Game1.VirtualWidth - _cardW / 2 - 24), MathHelper.Clamp(boss.Y, 150, 320));
            _stagger = name == null ? 0 : MathF.Min(0.05f, (look == Look.Stone ? 0.3f : 0.4f) / name.Length);  // the laser sweeps across quicker
            _landAt = name == null ? LetterStart : First + (name.Length - 1) * _stagger + Fly;
            _barAt = _landAt;
            _release = name == null ? Slide + Hold : _landAt + Hold;
        }

        public void Update(float dt)
        {
            JustLanded = Passing(Land, dt);
            JustSlammed = _name != null && Passing(_landAt, dt);
            if (_name != null)
                switch (_look)
                {
                    case Look.Frost: if (Passing(First - 0.15f, dt)) Sfx.Play("beam", 0.35f, 0.3f); break;  // the cold wind whooshing in
                    case Look.Roots: if (Passing(First - 0.05f, dt)) Sfx.Play("golem_grind", 0.45f, 0.3f); break;  // roots grinding up out of the ground
                    case Look.Stone:  // his laser, then it all crumbling
                        if (Passing(First - 0.04f, dt)) Sfx.Play("beam", 0.45f, 0.7f);
                        if (Passing(_release, dt)) Sfx.Play("golem_crumble", 0.35f);
                        break;
                }
            if (_t >= 0) _t += dt;
        }

        private bool Passing(float at, float dt) => _t >= 0 && _t < at && _t + dt >= at;  // gets to that time this frame
        private float Fly => _look switch { Look.Frost => FrostFly, Look.Roots => RootFly, Look.Stone => StoneCarve, _ => LetterTime };
        private float First => _look == Look.Stone ? StoneStart : LetterStart;  // when the first letter starts coming in
        internal static float BackOut(float x) { x = MathHelper.Clamp(x, 0, 1) - 1; return 1 + 2.70158f * x * x * x + 1.70158f * x * x; }  // overshoots then settles
        private static float Hash(float x) { x = MathF.Sin(x) * 43758.5453f; return x - MathF.Floor(x); }  // 0..1, the same every frame
        internal static void Seg(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, float w, Color c) { var d = b - a; sb.Draw(pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(d.Length(), w), SpriteEffects.None, 0f); }
        private static Vector2 Bez(Vector2 a, Vector2 c, Vector2 b, float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
        private static float EaseOut(float x) { x = MathHelper.Clamp(x, 0, 1); return 1 - (1 - x) * (1 - x) * (1 - x); }
        private static float EaseIn(float x) { x = MathHelper.Clamp(x, 0, 1); return x * x * x; }
        private static float InOut(float x) { x = MathHelper.Clamp(x, 0, 1); return x < 0.5f ? 4 * x * x * x : 1 - MathF.Pow(-2 * x + 2, 3) / 2; }

        // 0..1 how far the bars and the zoom are in (the HUD fades out by this)
        public float In => _t < 0 ? 0 : _t < _release ? EaseOut(_t / Slide) : 1 - EaseOut((_t - _release) / Slide);

        // Pushes the camera in on the boss's spot, scaled about it so it stays put while the room grows around it
        public Matrix Zoom() => ZoomAt(In);
        private Matrix ZoomAt(float k)
        {
            float z = 1 + _push * k;
            var screen = new Vector2(Game1.VirtualWidth, Game1.VirtualHeight);
            var at = Vector2.Clamp(Vector2.Lerp(_focus, _to, k), screen - (screen - _focus) * z, _focus * z);  // slides over, but never past the room's edges
            return Matrix.CreateTranslation(-_focus.X, -_focus.Y, 0) * Matrix.CreateScale(z, z, 1) * Matrix.CreateTranslation(at.X, at.Y, 0);
        }

        // Health bar: how open it is (overshoots a lil so it pops), how full it's allowed to look yet, and the cream tip's strength
        public float BarOpen => _t < _barAt ? 0 : _t >= _barAt + Pop ? 1 : BackOut((_t - _barAt) / Pop);
        private float Charge(float delay) => _t < 0 ? 0 : (_t - _barAt - Pop - delay) / Fill;  // 0..1 through the fill
        public float BarFill(float real) => Charge(Lag) >= 1 ? real : real * InOut(Charge(Lag));  // flows in, trailing the lead
        public float BarLead(float ghost) => Charge(0) >= 1 ? ghost : MathF.Min(ghost, EaseOut(Charge(0)));  // the lighter lag color out in front while it charges (after that it's the normal hurt ghost)
        public float Tip => _t < _barAt + Pop ? 0 : 1 - MathHelper.Clamp((_t - _barAt - Pop - Fill - Lag) / 0.45f, 0, 1);
        // Boing once it's full: the bar stretches tall and springs back a couple times
        public float BarBounce { get { float s = _t - _barAt - Pop - Fill - Lag; return _t < 0 || s < 0 ? 1 : 1 + 0.35f * MathF.Exp(-s * 6) * MathF.Sin(s * 24); } }

        // Where the bar sits: under the name beside the boss (over it for the plant), then it flies up to home (its usual spot) as the camera pulls out
        public Rectangle BarRect(Rectangle home)
        {
            if (_t < 0) return home;
            float y = _name == null ? _card.Y : _look == Look.Roots ? _card.Y - _font.LineSpacing * _scale * 0.5f - 18 - BarH : _card.Y + _font.LineSpacing * _scale * 0.5f + 6;  // over the name for the plant, its roots come up under it
            var card = new Vector2(_card.X - _cardW / 2, y);
            float u = _t < _release ? 0 : InOut((_t - _release) / Slide);
            var at = Vector2.Lerp(card, home.Location.ToVector2(), u);
            return new Rectangle((int)at.X, (int)at.Y, (int)MathHelper.Lerp(_cardW, home.Width, u), (int)MathHelper.Lerp(BarH, home.Height, u));
        }

        // Letterbox: the top one comes down from the top edge over the ceiling and its rock tiles (ceiling = their bottom edge), the bottom one up from the edge
        public void DrawBars(SpriteBatch spriteBatch, Texture2D pixel, int ceiling, float alpha)
        {
            int h = (int)MathF.Round(Bars * In);
            if (h <= 0) return;
            spriteBatch.Draw(pixel, new Rectangle(0, 0, Game1.VirtualWidth, (int)MathF.Round((ceiling + Bars) * In)), Color.Black * alpha);
            spriteBatch.Draw(pixel, new Rectangle(0, Game1.VirtualHeight - h, Game1.VirtualWidth, h), Color.Black * alpha);
        }

        // The name beside the boss: letters come in (each boss its own way, see Look), the last one slams (a ring of bars bursting out
        // with the boss's own stuff flying off it, a bloom), a shine runs across, then at the end it all breaks up
        public void DrawName(SpriteBatch spriteBatch, Texture2D pixel, float alpha)
        {
            if (_t < 0 || _name == null || _t > _release + Melt + _name.Length * 0.03f + 0.1f) return;
            float lineH = _font.LineSpacing * _scale, textW = _font.MeasureString(_name).X * _scale;
            var start = new Vector2(_card.X - textW / 2, _card.Y - lineH * 0.5f - 6);
            float shown = MathHelper.Clamp((_t - First) / 0.2f, 0, 1) * (1 - MathHelper.Clamp((_t - _release) / Melt, 0, 1));
            Hud.Glow(spriteBatch, _card, new Vector2(_cardW + 170, lineH + 90), Color.Black * 0.5f * shown * alpha);  // darkens the cave behind it so it reads
            if (_look == Look.Frost) Breath(spriteBatch, pixel, textW, alpha);
            if (_look == Look.Roots) Roots(spriteBatch, pixel, start, alpha);
            if (_look == Look.Stone) Laser(spriteBatch, pixel, start, alpha);

            float since = _t - _landAt;
            if (since >= 0 && since < 0.45f)  // the slam: a ring of short bars bursting out and a quick bloom
            {
                float v = since / 0.45f, r = 30 + 380 * MathF.Pow(v, 0.6f), w = MathF.Max(1, 8 * (1 - v));
                var ring = _look switch { Look.Frost => FrostWhite, Look.Roots => Color.Lerp(Color.White, VineArt.LeafLight, 0.5f), Look.Stone => Color.Lerp(Color.White, Golem.VeinLight, 0.5f), _ => Color.Lerp(Color.White, _color, 0.3f) };
                for (int i = 0; i < 64; i++)
                {
                    float a = i * MathHelper.TwoPi / 64;
                    var dir = new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.6f);
                    var at = _card + dir * r;
                    float out1 = MathF.Atan2(dir.Y, dir.X);
                    spriteBatch.Draw(pixel, at, null, ring * 0.8f * (1 - v) * alpha, a + MathHelper.PiOver2, new Vector2(0.5f), new Vector2(r * MathHelper.TwoPi / 64 * 0.7f, w), SpriteEffects.None, 0f);
                    switch (_look)
                    {
                        case Look.Frost:  // frosts over: ice shards poke out off the ring and little sparkles twinkle out past it
                            if (i % 2 == 0) spriteBatch.Draw(pixel, at, null, FrostBlue * 0.85f * (1 - v) * alpha, out1, new Vector2(0, 0.5f), new Vector2((6 + 14 * (i * 7 % 5) / 5f) * (1 - v), w * 0.7f + 1), SpriteEffects.None, 0f);
                            if (i % 5 == 0)
                            {
                                var spark = at + dir * (8 + 34 * v);
                                float tw = (0.6f + 0.4f * MathF.Sin(_t * 30 + i)) * (1 - v) * alpha;
                                spriteBatch.Draw(pixel, new Rectangle((int)spark.X - 3, (int)spark.Y, 7, 1), FrostWhite * tw);
                                spriteBatch.Draw(pixel, new Rectangle((int)spark.X, (int)spark.Y - 3, 1, 7), FrostWhite * tw);
                            }
                            break;
                        case Look.Roots:  // leaves burst off it, spinning out and dropping
                            if (i % 2 == 0) VineArt.DrawLeaf(spriteBatch, pixel, at + dir * (6 + 40 * v) + new Vector2(0, 30 * v * v), out1 + v * 6 + i, 10 * (1 - v * 0.5f), i % 4 == 0 ? VineArt.LeafLight : VineArt.Leaf, (1 - v) * alpha);
                            break;
                        case Look.Stone:  // rock chunks fly off it and drop, a cyan chip here and there
                            if (i % 2 == 0)
                            {
                                var chunk = at + dir * (8 + 50 * v) + new Vector2(0, 70 * v * v);
                                float cs = (3 + i % 3 * 1.5f) * (1 - v * 0.4f);
                                spriteBatch.Draw(pixel, new Rectangle((int)(chunk.X - cs / 2), (int)(chunk.Y - cs / 2), (int)MathF.Ceiling(cs), (int)MathF.Ceiling(cs)), (i % 8 == 0 ? Golem.VeinLight : i % 4 == 0 ? RockDark : Rock) * (1 - v) * alpha);
                            }
                            break;
                        default:  // it burns: flames lick out off the ring (yellow at the base, red at the tips) and embers fly off and float up
                            float flick = 0.5f + 0.5f * MathF.Sin(_t * 40 + i * 2.7f), len = (8 + 16 * flick) * (1 - v);
                            spriteBatch.Draw(pixel, at, null, new Color(255, 70, 20) * 0.75f * (1 - v) * alpha, out1, new Vector2(0, 0.5f), new Vector2(len, w * 1.3f + 2), SpriteEffects.None, 0f);
                            spriteBatch.Draw(pixel, at, null, new Color(255, 200, 60) * 0.9f * (1 - v) * alpha, out1, new Vector2(0, 0.5f), new Vector2(len * 0.55f, w * 0.8f + 1), SpriteEffects.None, 0f);
                            if (i % 3 == 0)
                            {
                                var ember = at + dir * (10 + 40 * v) + new Vector2(MathF.Sin(i * 1.3f + _t * 9) * 4, -50 * v * (0.5f + 0.5f * MathF.Sin(i * 0.9f)));
                                spriteBatch.Draw(pixel, new Rectangle((int)ember.X - 1, (int)ember.Y - 1, 3, 3), Color.Lerp(new Color(255, 230, 140), new Color(255, 60, 20), v) * (1 - v) * alpha);
                            }
                            break;
                    }
                }
                var bloom = _look switch { Look.Frost => FrostBlue, Look.Roots => VineArt.LeafLight, Look.Stone => Golem.VeinLight, _ => Color.White };
                Hud.Glow(spriteBatch, _card, new Vector2(_cardW * 1.6f, lineH * 2.4f) * (_look == Look.Frost ? 1 + 0.5f * v : 1), bloom * 0.6f * (1 - v) * (Settings.CalmFlash ? 0.3f : 1f) * alpha);  // frost: a puff of cold mist
            }

            float shine = (since - 0.15f) / 0.45f * (_name.Length + 4) - 2;  // which letter the shine's on
            for (int i = 0; i < _name.Length; i++)
            {
                if (_name[i] == ' ') continue;
                string ch = _name[i].ToString();
                var size = _font.MeasureString(ch) * _scale;
                var home = Home(i, start);
                var (go, u, landed, melt) = Clock(i);
                if (go <= 0) continue;
                float e = EaseOut(u);
                Vector2 at;
                float scale, rot, a;
                Color c;
                switch (_look)
                {
                    case Look.Frost:  // blown in off the top right: swoops down past its spot and curls back up into it tumbling, pops, thaws from frosty white into its color. then it goes black, sinks and crumbles
                    {
                        var bend = new Vector2(MathHelper.Lerp(Gust.X, home.X, 0.3f), home.Y + 70 + 25 * MathF.Sin(i * 1.7f));
                        at = Bez(Gust, bend, home, e) + new Vector2(0, MathF.Sin(go * 14 + i) * 8 * (1 - e) + 6 * melt);
                        scale = _scale * (u < 1 ? 0.55f + 0.45f * e : 1 + 0.15f * MathF.Max(0, 1 - landed / 0.15f));
                        rot = -(1 - e) * 2.5f;
                        a = MathF.Min(1, u * 4) * (1 - MathHelper.Clamp((melt - 0.3f) * 2.5f, 0, 1)) * alpha;
                        c = Color.Lerp(FrostWhite, _color, MathHelper.Clamp(landed / 0.4f, 0, 1));
                        for (int k = 4; k >= 1 && u < 1; k--)  // puffs of mist in its wake
                            Hud.Glow(spriteBatch, Bez(Gust, bend, home, EaseOut(u - k * 0.07f)), new Vector2(18 + 8 * k), FrostWhite * 0.3f * (1 - e) * a);
                        if (landed > 0 && landed < 0.3f)  // a lil frost burst as it lands
                            for (int k = 0; k < 6; k++)
                            {
                                float ang = k * MathHelper.TwoPi / 6 + i, v = landed / 0.3f;
                                var sp = home + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (size.X * 0.4f + 26 * v);
                                spriteBatch.Draw(pixel, new Rectangle((int)sp.X - 2, (int)sp.Y, 5, 1), FrostWhite * (1 - v) * alpha);
                                spriteBatch.Draw(pixel, new Rectangle((int)sp.X, (int)sp.Y - 2, 1, 5), FrostWhite * (1 - v) * alpha);
                            }
                        break;
                    }
                    case Look.Roots:  // rides up out of the ground on its root with a wriggle, springs past its spot and settles, fresh light green going to its color, swaying. withers and droops at the end
                        at = RootAt(i, home, BackOut(u)) - new Vector2(0, lineH * 0.3f) + new Vector2(0, 8 * melt);
                        scale = _scale * (0.5f + 0.5f * MathF.Min(1, u * 1.6f)) * (1 + 0.12f * MathF.Max(0, 1 - MathF.Abs(landed) / 0.15f));
                        rot = MathF.Sin(go * 18 + i) * 0.35f * (1 - u) + MathF.Sin(_t * 2 + i) * 0.04f;
                        a = MathF.Min(1, u * 4) * (1 - MathHelper.Clamp((melt - 0.35f) * 2.5f, 0, 1)) * alpha;
                        c = Color.Lerp(VineArt.LeafLight, _color, MathHelper.Clamp(landed / 0.3f, 0, 1));
                        break;
                    case Look.Stone:  // carved in place by his laser: white hot, cools through cyan into stone, the veins glowing behind it. goes dark at the end and crumbles
                        at = home + new Vector2(MathF.Sin(_t * 90 + i) * 1.5f * (1 - u), 0);
                        scale = _scale * (1.2f - 0.2f * e);
                        rot = 0;
                        a = MathF.Min(1, u * 5) * (1 - MathHelper.Clamp((melt - 0.25f) * 3f, 0, 1)) * alpha;
                        c = landed < 0 ? Color.White : Color.Lerp(Golem.VeinLight, StoneFace, MathHelper.Clamp(landed / 0.5f, 0, 1));
                        Hud.Glow(spriteBatch, home, size * 1.7f, Golem.Vein * (0.3f + 0.12f * MathF.Sin(_t * 4 + i)) * a);
                        break;
                    default:  // comes in from his side, a lil high, big and tilted, streaks behind it, a squash pop as it lands
                    {
                        var from = new Vector2(_side * -180, -26);
                        at = home + from * (1 - e) + new Vector2(0, -14 * melt);
                        scale = _scale * (u < 1 ? 1.7f - 0.7f * e : 1 + 0.18f * MathF.Max(0, 1 - landed / 0.15f)) * (1 + 0.3f * melt);
                        rot = (1 - e) * 0.5f * _side;
                        a = MathF.Min(1, u * 3) * (1 - MathHelper.Clamp(melt * 2.5f, 0, 1)) * alpha;
                        c = Color.Lerp(Color.White, _color, MathHelper.Clamp(landed / 0.25f, 0, 1));  // white hot as it lands
                        for (int k = 3; k >= 1 && u < 1; k--)
                            spriteBatch.DrawString(_font, ch, at + from * (1 - e) * k * 0.12f, _color * 0.25f * (1 - e) * a, rot, size / _scale / 2, scale, SpriteEffects.None, 0f);
                        break;
                    }
                }
                if (since > 0) c = Color.Lerp(c, Color.White, 0.8f * MathF.Exp(-(i - shine) * (i - shine) / 2));
                c = Color.Lerp(c, _look switch { Look.Frost => Dust, Look.Roots => VineArt.Dry, Look.Stone => RockDark, _ => c }, MathHelper.Clamp(melt * 2.5f, 0, 1));  // goes black / dry / dark before it breaks up
                var origin = size / _scale / 2;
                if (a > 0)
                {
                    foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) })
                        spriteBatch.DrawString(_font, ch, at + o, Color.Black * a, rot, origin, scale, SpriteEffects.None, 0f);
                    spriteBatch.DrawString(_font, ch, at, c * a, rot, origin, scale, SpriteEffects.None, 0f);
                }
                if (melt > 0 && melt < 1)  // breaks up: bits drifting up and away (fire), black dust settling (frost), dry leaves fluttering down (roots), rocks dropping (stone)
                    for (int k = 0; k < (_look == Look.Fire ? 8 : 12); k++)
                    {
                        float H(int n) => Hash(i * 12.9898f + k * 78.233f + n * 37.719f);
                        var bitFrom = home + new Vector2((H(0) - 0.5f) * size.X, (H(1) - 0.5f) * size.Y);
                        switch (_look)
                        {
                            case Look.Roots:
                                VineArt.DrawLeaf(spriteBatch, pixel, bitFrom + new Vector2(MathF.Sin(melt * 7 + H(2) * 6) * 16 + (H(3) - 0.5f) * 40 * melt, melt * melt * 90 + 10 * melt), MathF.Sin(melt * 9 + H(2) * 6) * 1.2f, 7, Color.Lerp(VineArt.Dry, VineArt.Leaf, H(4)), (1 - melt) * alpha);
                                continue;
                            case Look.Stone:
                            {
                                var rock = bitFrom + new Vector2((H(2) - 0.5f) * 50 * melt, melt * melt * 170 - 18 * melt * H(3));
                                float rs = 2 + 4 * H(5);
                                spriteBatch.Draw(pixel, new Rectangle((int)(rock.X - rs / 2), (int)(rock.Y - rs / 2), (int)MathF.Ceiling(rs), (int)MathF.Ceiling(rs)), (k % 5 == 0 ? Golem.Vein : Color.Lerp(RockDark, Rock, H(4))) * (1 - melt) * alpha);
                                continue;
                            }
                        }
                        bool frost = _look == Look.Frost;
                        var drift = frost ? new Vector2((H(2) - 0.5f) * 70 + _side * 40, 6 + H(3) * 45) : new Vector2((H(2) - 0.5f) * 90 + _side * -30, -30 - H(3) * 70);
                        var bit = bitFrom + drift * melt;
                        float bs = 1 + 3 * (1 - melt);
                        var col = frost ? Color.Lerp(Dust, new Color(55, 58, 70), H(4)) : Color.Lerp(_color, Cream, H(4));
                        spriteBatch.Draw(pixel, new Rectangle((int)(bit.X - bs / 2), (int)(bit.Y - bs / 2), (int)MathF.Ceiling(bs), (int)MathF.Ceiling(bs)), col * (1 - melt) * alpha);
                    }
            }
        }

        private Vector2 Home(int i, Vector2 start) => start + new Vector2(_font.MeasureString(_name[..i]).X * _scale, 0) + _font.MeasureString(_name[i].ToString()) * _scale / 2;  // middle of letter i
        // Letter i: seconds since it started coming in, 0..1 through coming in, seconds since it landed, 0..1 through breaking up
        private (float Go, float U, float Landed, float Melt) Clock(int i)
        {
            float go = _t - (First + i * _stagger);
            return (go, MathHelper.Clamp(go / Fly, 0, 1), go - Fly, MathHelper.Clamp((_t - _release - i * 0.03f) / Melt, 0, 1));
        }

        // Roots: one per letter wriggling up from below the screen with the letter on its tip (s = 0 at the bottom, 1 at the tip), swaying
        private Vector2 RootAt(int i, Vector2 home, float s)
        {
            var bottom = new Vector2(home.X + 30 * MathF.Sin(i * 2.1f), Game1.VirtualHeight + 20);
            var tip = home + new Vector2(0, _font.LineSpacing * _scale * 0.3f);
            return Vector2.Lerp(bottom, tip, s) + new Vector2(MathF.Sin(s * 7 + i * 1.3f + _t * 2) * 14 * (1 - s * 0.6f), 0);
        }
        private void Roots(SpriteBatch spriteBatch, Texture2D pixel, Vector2 start, float alpha)
        {
            for (int i = 0; i < _name.Length; i++)  // same vines as its fight, leaves popping out once its letter's up, drying out at the end
            {
                var (go, u, landed, melt) = Clock(i);
                if (_name[i] == ' ' || go <= 0) continue;
                var home = Home(i, start);
                int at = i;
                VineArt.Draw(spriteBatch, pixel, s => RootAt(at, home, s), BackOut(u), 9, 3, MathHelper.Clamp(landed / 0.3f, 0, 1), melt, (1 - melt) * alpha, i);
            }
        }

        // Stone: the golem's eye fires as he lands and the beam sweeps across the name carving it, sparks and chips spraying off where it hits
        private void Laser(SpriteBatch spriteBatch, Texture2D pixel, Vector2 start, float alpha)
        {
            float on = First - 0.12f, off = _landAt - Fly + 0.05f;  // charges just before the first letter, done once the last one's carved
            if (_t < on || _t > off + 0.15f) return;
            float fade = MathHelper.Clamp((_t - on) / 0.08f, 0, 1) * (1 - MathHelper.Clamp((_t - off) / 0.15f, 0, 1)) * alpha;
            Hud.Glow(spriteBatch, _eye, new Vector2(40 + 10 * MathF.Sin(_t * 40)), Golem.VeinLight * 0.8f * fade);  // his eye lit up
            if (_t < First - 0.04f) return;
            float along = MathHelper.Clamp((_t - First) / MathF.Max(1e-3f, _stagger * (_name.Length - 1)), 0, 1) * (_name.Length - 1);
            int at = (int)along;
            var hit = Vector2.Lerp(Home(at, start), Home(Math.Min(at + 1, _name.Length - 1), start), along - at);
            Seg(spriteBatch, pixel, _eye, hit, 12, Golem.Vein * 0.3f * fade);
            Seg(spriteBatch, pixel, _eye, hit, 5, Golem.Vein * 0.9f * fade);
            Seg(spriteBatch, pixel, _eye, hit, 2, Color.White * fade);
            Hud.Glow(spriteBatch, hit, new Vector2(56), Golem.VeinLight * 0.7f * fade);
            for (int n = 0; n < 16; n++)  // sparks and stone chips flying up off it and falling
            {
                float life = (_t * 4 + n * 0.37f) % 1, ang = -MathHelper.PiOver2 + (Hash(n * 3.1f) - 0.5f) * 2.6f;
                var p = hit + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * 70 * life + new Vector2(0, 140 * life * life);
                int sz = n % 3 == 0 ? 3 : 2;
                spriteBatch.Draw(pixel, new Rectangle((int)p.X, (int)p.Y, sz, sz), (n % 3 == 0 ? Rock : Color.Lerp(Color.White, Golem.Vein, life)) * (1 - life) * fade);
            }
        }

        // Frost: the cold wind the letters ride in on, off the top right, swooping down and curling in along the name and on past it:
        // streaks, swelling puffs of mist and ice glints, widening as it comes
        private void Breath(SpriteBatch spriteBatch, Texture2D pixel, float textW, float alpha)
        {
            float on = LetterStart - 0.2f, off = _landAt + 0.3f;
            if (_t < on || _t > off + 0.4f) return;
            float fade = MathHelper.Clamp((_t - on) / 0.15f, 0, 1) * (1 - MathHelper.Clamp((_t - off) / 0.4f, 0, 1)) * alpha;
            var bend = new Vector2(MathHelper.Lerp(Gust.X, _card.X, 0.3f), _card.Y + 70);
            var end = new Vector2(_card.X - textW / 2 - 40, _card.Y);
            for (int k = 0; k < 28; k++)
            {
                float u = (_t * 1.8f + k * 0.37f) % 1, spread = ((k * 0.618f) % 1 - 0.5f) * (20 + 90 * u), life = MathF.Sin(u * MathHelper.Pi);
                var along = 2 * (1 - u) * (bend - Gust) + 2 * u * (end - bend);
                float ang = MathF.Atan2(along.Y, along.X);
                var p = Bez(Gust, bend, end, u) + new Vector2(-MathF.Sin(ang), MathF.Cos(ang)) * spread;
                spriteBatch.Draw(pixel, p, null, FrostWhite * 0.55f * life * fade, ang, new Vector2(0.5f, 0.5f), new Vector2(26 + 30 * u, 2), SpriteEffects.None, 0f);
                if (k % 2 == 0) Hud.Glow(spriteBatch, p, new Vector2(20 + 50 * u), Color.Lerp(FrostWhite, FrostBlue, u) * 0.22f * life * fade);
                if (k % 3 == 0) spriteBatch.Draw(pixel, new Rectangle((int)p.X, (int)p.Y + 6, 2, 2), FrostWhite * (0.5f + 0.5f * MathF.Sin(_t * 25 + k)) * fade);
            }
        }
    }
}
