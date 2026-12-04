namespace OpenSekai.NextSekai
{
    /// <summary>
    /// What a running engine asks of the game: drawing, sound and particles. Coordinates are Sonolus screen units
    /// (y from -1 at the bottom to 1 at the top, x scaled by the aspect ratio). Calls arrive during
    /// <see cref="SonolusPlayRuntime.Step"/>; an implementation must not allocate per call.
    /// </summary>
    public interface ISonolusPlayHost
    {
        /// <summary>Whether the skin has the sprite; an engine falls back to other sprites when it does not.</summary>
        bool HasSprite(int spriteId);

        bool HasEffectClip(int clipId);

        bool HasParticleEffect(int effectId);

        /// <summary>Draws a sprite on the quad (x1, y1) (x2, y2) (x3, y3) (x4, y4): bottom left, top left, top right, bottom right.</summary>
        void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4,
            double z, double alpha);

        /// <summary>Plays a clip now (<paramref name="time"/> is NaN) or at a music time.</summary>
        void PlayEffect(int clipId, double time, double minDistance);

        /// <summary>Starts a looped clip now (<paramref name="time"/> is NaN) or at a music time; returns its handle.</summary>
        int PlayLoopedEffect(int clipId, double time);

        /// <summary>Stops a looped clip now (<paramref name="time"/> is NaN) or at a music time.</summary>
        void StopLoopedEffect(int handle, double time);

        /// <summary>Spawns a particle effect on a quad; returns its handle.</summary>
        int SpawnParticleEffect(int effectId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4, double duration, bool loop);

        void MoveParticleEffect(int handle, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4);

        void DestroyParticleEffect(int handle);
    }

    /// <summary>A host that has every sprite, clip and effect and does nothing with them.</summary>
    public class NullSonolusPlayHost : ISonolusPlayHost
    {
        private int _nextHandle = 1;

        public virtual bool HasSprite(int spriteId) => true;

        public virtual bool HasEffectClip(int clipId) => true;

        public virtual bool HasParticleEffect(int effectId) => true;

        public virtual void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4, double z, double alpha)
        {
        }

        public virtual void PlayEffect(int clipId, double time, double minDistance)
        {
        }

        public virtual int PlayLoopedEffect(int clipId, double time) => _nextHandle++;

        public virtual void StopLoopedEffect(int handle, double time)
        {
        }

        public virtual int SpawnParticleEffect(int effectId, double x1, double y1, double x2, double y2, double x3,
            double y3, double x4, double y4, double duration, bool loop) => _nextHandle++;

        public virtual void MoveParticleEffect(int handle, double x1, double y1, double x2, double y2, double x3,
            double y3, double x4, double y4)
        {
        }

        public virtual void DestroyParticleEffect(int handle)
        {
        }
    }
}
