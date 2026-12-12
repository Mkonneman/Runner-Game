using Microsoft.Xna.Framework;

namespace Runner_Game
{
    /// <summary>
    /// Cave diamonds bursting out of a beaten boss: the crash shards' pop and fall, drawn as the spinning 3D gems from the caves
    /// </summary>
    public class GemBurstParticleSystem : CrashParticleSystem
    {
        private Gem3D _gem3D;

        public GemBurstParticleSystem(Game game, int maxBursts) : base(game, maxBursts) { }

        protected override void InitializeConstants()
        {
            base.InitializeConstants();
            textureFilename = "Images/Gameplay/diamond";  // the base still wants a texture, the 3D gem draws instead
            minNumParticles = 5;
            maxNumParticles = 8;
        }

        protected override void LoadContent()
        {
            base.LoadContent();
            _gem3D = new Gem3D(GraphicsDevice);
        }

        protected override void InitializeParticle(Particle p, Vector2 where)
        {
            base.InitializeParticle(p, where);
            p.Scale = RandomHelper.NextFloat(0.6f, 1f);  // the diamond art is bigger than a shard
        }

        public override void Draw(GameTime gameTime)
        {
            foreach (var p in particles)
                if (p.Active) _gem3D.Draw(p.Position, 11 * p.Scale, p.TimeSinceStart * 6 + p.Rotation, TransformMatrix, p.Color.A / 255f);  // same size as the cave pickups
        }
    }
}
