using Microsoft.Xna.Framework;

namespace Runner_Game
{
    /// <summary>
    /// Cave diamonds bursting out of a beaten boss: the crash shards' pop and fall, with the diamond art
    /// </summary>
    public class GemBurstParticleSystem : CrashParticleSystem
    {
        public GemBurstParticleSystem(Game game, int maxBursts) : base(game, maxBursts) { }

        protected override void InitializeConstants()
        {
            base.InitializeConstants();
            textureFilename = "Images/Gameplay/diamond";
            minNumParticles = 5;
            maxNumParticles = 8;
        }

        protected override void InitializeParticle(Particle p, Vector2 where)
        {
            base.InitializeParticle(p, where);
            p.Scale = RandomHelper.NextFloat(0.6f, 1f);  // the diamond art is bigger than a shard
            p.AngularVelocity *= 0.3f;                   // tumbles instead of spinning
        }
    }
}
