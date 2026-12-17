using System;
using System.Reflection;
using Microsoft.Xna.Framework.Media;

namespace Runner_Game
{
    /// <summary>
    /// All the music goes through here so every switch fades: the old song fades out, the new one fades in at its own speed
    /// (the calm menu groove takes its time, run songs come in quicker). Calling Play with the song that's already on just keeps it going
    /// </summary>
    public static class Music
    {
        private const float FadeOut = 0.7f;
        private static Song _next;
        private static float _level, _fadeIn = 1f, _nextFadeIn, _nextSkip, _stopFade = FadeOut;
        private static bool _stopping;

        // Gameplay sets this each frame (Time Slow makes it quiet), Play puts it back to 1
        public static float Duck = 1f;

        // skip = seconds into the song to start at (the golem's song when you start past the hallway)
        public static void Play(Song song, float fadeIn = 1f, float skip = 0f)
        {
            Duck = 1f;
            if (song == null) return;
            bool on = MediaPlayer.State == MediaState.Playing && MediaPlayer.Queue.ActiveSong == song;
            if (on && _next == null) { _stopping = false; _fadeIn = fadeIn; return; }  // already playing, keep it (and cancel a stop)
            if (_next == song) return;  // already waiting to come in
            if (MediaPlayer.State == MediaState.Playing && _level > 0.01f) { _next = song; _nextFadeIn = fadeIn; _nextSkip = skip; _stopping = false; return; }  // fade the old one out first
            Start(song, fadeIn, skip);
        }

        // Fades out, then stops (fadeOut lets the boss win tune fade with the closing circle)
        public static void Stop(float fadeOut = FadeOut)
        {
            _next = null; _stopFade = fadeOut;
            if (MediaPlayer.State == MediaState.Playing) _stopping = true;
        }

        // Stops dead, no fade (the boss kill chime)
        public static void Cut() { _next = null; _stopping = false; _level = 0; MediaPlayer.Stop(); }

        private static void Start(Song song, float fadeIn, float skip)
        {
            _next = null; _stopping = false; _fadeIn = fadeIn; _level = 0;
            MediaPlayer.IsRepeating = song.Duration > TimeSpan.FromSeconds(30);  // short jingles (the boss win tune) play once, real songs loop
            MediaPlayer.Volume = 0;
            MediaPlayer.Play(song);
            if (skip > 0) Skip(song, skip);
        }

        // MonoGame's own start position moves the decoder while its music thread may be reading it, which crashed NVorbis.
        // This jumps under the lock that thread reads under, then it refills from the new spot and plays on by itself
        // shortcut: reaches into MonoGame internals (Song.stream, OggStream.prepareMutex), if an update renames them the song just starts from the top
        private static void Skip(Song song, float seconds)
        {
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            var stream = typeof(Song).GetField("stream", Hidden)?.GetValue(song);
            var mutex = stream?.GetType().GetField("prepareMutex", Hidden)?.GetValue(stream);
            var seek = stream?.GetType().GetMethod("SeekToPosition");
            if (mutex == null || seek == null) return;
            lock (mutex) seek.Invoke(stream, new object[] { TimeSpan.FromSeconds(seconds % song.Duration.TotalSeconds) });
        }

        public static void Update(float dt)
        {
            if (_next != null || _stopping)
            {
                _level -= dt / (_next == null ? _stopFade : FadeOut);
                if (_level <= 0)
                {
                    _level = 0;
                    if (_next != null) Start(_next, _nextFadeIn, _nextSkip);
                    else { MediaPlayer.Stop(); _stopping = false; }
                }
            }
            else _level = MathF.Min(1, _level + dt / MathF.Max(0.01f, _fadeIn));
            MediaPlayer.Volume = Settings.MusicVolume * _level * Duck;
        }
    }
}
