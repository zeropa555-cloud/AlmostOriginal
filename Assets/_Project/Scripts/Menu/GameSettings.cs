// ============================================================================
// Almost Original: Fake & Flip Simulator · GameSettings.cs
// Mekanik: Oyuncu ayarları: fare hassasiyeti, ses, görüş açısı, tam ekran, grafik kalitesi
//          (PlayerPrefs).
// Neden:   Ayarlar tek yerden okunsun; araç kendi görüş açısını kullanıp inince geri versin diye.
// ============================================================================

using UnityEngine;

namespace AlmostOriginal.Menu
{
    /// <summary>
    /// Oyuncu ayarları (fare hassasiyeti, ses, görüş açısı, tam ekran, grafik kalitesi).
    /// PlayerPrefs'te saklanır; oyun açılınca yüklenir. Diğer sistemler sadece okur (ör. MouseScale).
    /// </summary>
    public static class GameSettings
    {
        private const string KeyMouse = "ayar_fare";
        private const string KeyVolume = "ayar_ses";
        private const string KeyFov = "ayar_fov";
        private const string KeyFullscreen = "ayar_tamekran";
        private const string KeyQuality = "ayar_kalite";

        public const float MouseMin = 0.25f, MouseMax = 3f;
        public const float FovMin = 55f, FovMax = 90f;

        /// <summary>Fare hassasiyeti çarpanı (1 = varsayılan). Yürürken ve araba kamerasında kullanılır.</summary>
        public static float MouseScale { get; private set; } = 1f;
        public static float Volume { get; private set; } = 1f;
        public static float Fov { get; private set; } = 70f;
        public static bool Fullscreen { get; private set; } = true;
        public static int Quality { get; private set; }

        private static bool _loaded;

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            MouseScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouse, 1f), MouseMin, MouseMax);
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 1f));
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, 70f), FovMin, FovMax);
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
            ApplyAll();
        }

        public static void SetMouse(float v) { MouseScale = Mathf.Clamp(v, MouseMin, MouseMax); PlayerPrefs.SetFloat(KeyMouse, MouseScale); }
        public static void SetVolume(float v) { Volume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeyVolume, Volume); AudioListener.volume = Volume; }
        public static void SetFov(float v) { Fov = Mathf.Clamp(v, FovMin, FovMax); PlayerPrefs.SetFloat(KeyFov, Fov); ApplyFov(); }

        public static void SetFullscreen(bool on)
        {
            Fullscreen = on;
            PlayerPrefs.SetInt(KeyFullscreen, on ? 1 : 0);
            Screen.fullScreen = on;
        }

        public static void SetQuality(int level)
        {
            Quality = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
            PlayerPrefs.SetInt(KeyQuality, Quality);
            QualitySettings.SetQualityLevel(Quality, true);
        }

        public static void Save() => PlayerPrefs.Save();

        private static void ApplyAll()
        {
            AudioListener.volume = Volume;
            ApplyFov();
            if (!Application.isEditor) Screen.fullScreen = Fullscreen; // Editörde Game penceresini bozmasın.
            QualitySettings.SetQualityLevel(Quality, true);
        }

        // Yürürken kullanılan ana kamera. Araba kendi görüş açısını sürerken ayarlar, inince geri verir.
        private static void ApplyFov()
        {
            Camera cam = Camera.main;
            if (cam != null) cam.fieldOfView = Fov;
        }
    }
}
