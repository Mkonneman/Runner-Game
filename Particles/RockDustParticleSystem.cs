using Microsoft.Xna.Framework;

namespace Runner_Game
{
    /// <summary>
    /// Dust that trails off the top of falling rocks, tinted to match each rock.
    /// </summary>
    public class RockDustParticleSystem : ParticleSystem
    {
        // Color for the particles currently being added
        private Color _tint = Color.White;
        public float Size = 1f;  // smaller for the hover boot sparks
        private Vector2 _push;   // extra fling for big clouds, slows to a stop by the end of its life

        public RockDustParticleSystem(Game game) : base(game, 400) { }

        protected override void InitializeConstants()
        {
            textureFilename = "Images/Particles/particle";
            minNumParticles = 1;
            maxNumParticles = 1;

            // Overlapping dust layers into soft clouds
            DrawOrder = AlphaBlendDrawOrder;
        }

        /// <summary>
        /// Adds a puff of dust at a rock, in that rock's color
        /// </summary>
        public void PlaceDust(Vector2 where, Color tint)
        {
            _tint = tint;
            AddParticles(where);
        }

        /// <summary>
        /// A big cloud flung out from one spot (boss entrances): bigger puffs thrown out up to fling, slowing to a hang
        /// </summary>
        public void Cloud(Vector2 where, Color tint, int puffs, float spread, Vector2 fling, float size = 2f)
        {
            float keep = Size; Size = size; _tint = tint;
            for (int k = 0; k < puffs; k++)
            {
                _push = new Vector2(RandomHelper.NextFloat(-fling.X, fling.X), -RandomHelper.NextFloat(fling.Y * 0.3f, fling.Y));
                AddParticles(where + new Vector2(RandomHelper.NextFloat(-spread, spread), 0));
            }
            _push = Vector2.Zero; Size = keep;
        }

        protected override void InitializeParticle(Particle p, Vector2 where)
        {
            // Rocks fall down, so their dust drifts slightly up and spreads
            var offset = new Vector2(RandomHelper.NextFloat(-20, 20), RandomHelper.NextFloat(-6, 6));
            var velocity = new Vector2(RandomHelper.NextFloat(-25, 25), RandomHelper.NextFloat(-60, -20)) + _push;

            p.Initialize(where + offset, velocity, -_push / 1.6f, _tint,
                lifetime: RandomHelper.NextFloat(0.5f, 0.8f) * (_push == Vector2.Zero ? 1 : 2),  // clouds hang around longer
                scale: RandomHelper.NextFloat(2.5f, 4.0f) * Size,
                rotation: RandomHelper.NextFloat(0, MathHelper.TwoPi),
                angularVelocity: RandomHelper.NextFloat(-2f, 2f));
        }

        protected override void UpdateParticle(Particle particle, float dt)
        {
            base.UpdateParticle(particle, dt);

            // Fade out while keeping this rock's tint
            float normalizedLifetime = particle.TimeSinceStart / particle.Lifetime;
            particle.Color = particle.BaseColor * ((1 - normalizedLifetime) * 0.45f);

            particle.Scale += 0.8f * Size * dt; // Puffs will grow as they fade
        }
    }
}
