using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Media;

namespace NewShips
{
    public static class SoundManager
    {
        private static MediaPlayer _cannon = new MediaPlayer();
        private static MediaPlayer _explosion = new MediaPlayer();
        private static MediaPlayer _splash = new MediaPlayer();
        private static MediaPlayer _sunk = new MediaPlayer();

        private static bool _loaded = false;

        public static void Load()
        {
            if (_loaded) return;
            try
            {
                string base_dir = AppDomain.CurrentDomain.BaseDirectory;
                _cannon.Open(new Uri(Path.Combine(base_dir, "Sounds", "CannonShot.mp3")));
                _explosion.Open(new Uri(Path.Combine(base_dir, "Sounds", "Explosion.mp3")));
                _splash.Open(new Uri(Path.Combine(base_dir, "Sounds", "WaterSplash.mp3")));
                _sunk.Open(new Uri(Path.Combine(base_dir, "Sounds", "ShipSunk.mp3")));
                _loaded = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[SoundManager] Load error: " + ex.Message);
            }
        }

        public static void PlayCannon() => Play(_cannon);
        public static void PlayExplosion() => Play(_explosion);
        public static void PlaySplash() => Play(_splash);
        public static void PlaySunk() => Play(_sunk);

        private static void Play(MediaPlayer player)
        {
            try
            {
                player.Stop();
                player.Position = TimeSpan.Zero;
                player.Play();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[SoundManager] Play error: " + ex.Message);
            }
        }
    }
}

