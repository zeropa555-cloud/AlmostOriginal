// ============================================================================
// Almost Original: Fake & Flip Simulator · GameMenu.cs
// Mekanik: Ana menü, duraklatma menüsü ve ayarlar: Yeni Oyun / Devam Et / Ayarlar / Çıkış; menü
//          açıkken zaman durur.
// Neden:   Prototipte bile oynanabilir bir giriş-çıkış akışı olsun diye.
// ============================================================================

using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using AlmostOriginal.Repair;
using AlmostOriginal.Vehicle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlmostOriginal.Menu
{
    /// <summary>
    /// Ana menü, duraklatma menüsü ve ayarlar (prototip, gri kutu).
    /// Oyun ana menüyle açılır (Yeni Oyun / Devam Et / Ayarlar / Çıkış). Oyunda [Esc] duraklatır
    /// (başka bir ekran açık değilse; mini oyunlar Esc'i kendileri kapatmak için kullanır).
    /// Menü açıkken zaman durur (timeScale 0), ses duraklar, oyuncu hareket edemez.
    /// Arayüz kodla kurulur; kendi Canvas'ı en üstte çizilir. Kare başına iş O(1).
    /// </summary>
    public sealed class GameMenu : MonoBehaviour
    {
        [Tooltip("Kapalıysa oyun doğrudan başlar (editörde hızlı test için).")]
        [SerializeField] private bool showMainMenuOnStart = true;

        private enum MenuScreen { None, Main, Pause, Settings }

        private MenuScreen _screen = MenuScreen.None;
        private MenuScreen _settingsBack = MenuScreen.Main;
        private FirstPersonController _player;
        private Interactor _interactor;
        private PickupTruck _truck;
        private bool _disabledInteractor;
        private bool _wasFreeLastFrame; // Esc aynı karede mini oyunu kapattıysa duraklatma açılmasın.

        private GameObject _root;
        private GameObject _main;
        private GameObject _pause;
        private GameObject _settings;
        private Text _qualityLabel;
        private Text _fullscreenLabel;

        public bool IsOpen => _screen != MenuScreen.None;

        private void Awake()
        {
            GameSettings.Load();
            _player = FindAnyObjectByType<FirstPersonController>();
            _interactor = FindAnyObjectByType<Interactor>();
            _truck = FindAnyObjectByType<PickupTruck>();
            EnsureUiInput();
            BuildUi();
            Show(MenuScreen.None);
        }

        private void Start()
        {
            if (showMainMenuOnStart) Show(MenuScreen.Main);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f; // Sahne yeniden yüklenirken zaman donuk kalmasın.
            AudioListener.pause = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            switch (_screen)
            {
                case MenuScreen.None: if (_wasFreeLastFrame) Show(MenuScreen.Pause); break;
                case MenuScreen.Pause: Resume(); break;
                case MenuScreen.Settings: CloseSettings(); break;
                // Ana menüde Esc bir şey yapmaz.
            }
        }

        private void LateUpdate()
        {
            bool driving = _truck != null && _truck.IsDriving;
            bool walking = _interactor != null && _interactor.isActiveAndEnabled;
            _wasFreeLastFrame = _screen == MenuScreen.None && (walking || driving);
        }

        // ---------------- Ekranlar ----------------

        private void Show(MenuScreen screen)
        {
            MenuScreen before = _screen;
            _screen = screen;
            _main.SetActive(screen == MenuScreen.Main);
            _pause.SetActive(screen == MenuScreen.Pause);
            _settings.SetActive(screen == MenuScreen.Settings);
            _root.SetActive(screen != MenuScreen.None);

            if (screen != MenuScreen.None && before == MenuScreen.None) Freeze(true);
            else if (screen == MenuScreen.None && before != MenuScreen.None) Freeze(false);
        }

        private void Freeze(bool on)
        {
            Time.timeScale = on ? 0f : 1f;
            AudioListener.pause = on;
            if (_player != null) _player.InputLocked = on;
            if (on)
            {
                if (_interactor != null && _interactor.enabled)
                {
                    _interactor.ClearPrompt();
                    _interactor.enabled = false;
                    _disabledInteractor = true;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                if (_disabledInteractor && _interactor != null) _interactor.enabled = true;
                _disabledInteractor = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void NewGame() => Show(MenuScreen.None);

        private void Resume() => Show(MenuScreen.None);

        private void OpenSettings()
        {
            _settingsBack = _screen;
            RefreshSettingsLabels();
            Show(MenuScreen.Settings);
        }

        private void CloseSettings()
        {
            GameSettings.Save();
            Show(_settingsBack);
        }

        // Kayıt sistemi yok: ana menüye dönmek sahneyi baştan yükler (oyun sıfırlanır).
        private void BackToMainMenu()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            // Statik sayaçlar sahneyle birlikte sıfırlanmaz: görevler, gün sayaçları ve parça stoğu baştan başlasın.
            AlmostOriginal.Day.DayStats.ResetForNewGame();
            AlmostOriginal.Products.PartStock.ResetForNewGame();
            AlmostOriginal.Products.ProductRegistry.ResetForNewGame();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------- Arayüz ----------------

        private void EnsureUiInput()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUi()
        {
            // Kendi Canvas'ı: bütün oyun arayüzünün üstünde çizilsin.
            _root = new GameObject("Menuler", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            _root.AddComponent<GraphicRaycaster>();
            Stretch((RectTransform)_root.transform);
            GameObject dim = ProtoUi.Panel(_root.transform, "Karartma", new Color(0.03f, 0.035f, 0.05f, 0.88f));
            Stretch((RectTransform)dim.transform);

            _main = Column("AnaMenu", 520f);
            Text title = ProtoUi.Label(_main.transform, 54, FontStyle.Bold, TextAnchor.MiddleCenter);
            title.text = "ALMOST ORIGINAL";
            Size(title.gameObject, 70f);
            Text subtitle = ProtoUi.Label(_main.transform, 24, FontStyle.Normal, TextAnchor.MiddleCenter);
            subtitle.text = "Fake & Flip Simulator";
            subtitle.color = new Color(1f, 0.82f, 0.3f);
            Size(subtitle.gameObject, 36f);
            Spacer(_main.transform, 30f);
            MenuButton(_main.transform, "Yeni Oyun", new Color(0.2f, 0.5f, 0.3f), NewGame);
            Button cont = MenuButton(_main.transform, "Devam Et  (kayıt yakında)", new Color(0.25f, 0.27f, 0.32f), () => { });
            cont.interactable = false; // Kayıt sistemi 10. haftada.
            MenuButton(_main.transform, "Ayarlar", new Color(0.25f, 0.3f, 0.42f), OpenSettings);
            MenuButton(_main.transform, "Çıkış", new Color(0.4f, 0.22f, 0.22f), Quit);
            Spacer(_main.transform, 24f);
            Text studio = ProtoUi.Label(_main.transform, 16, FontStyle.Normal, TextAnchor.MiddleCenter);
            studio.text = "Varkhun · prototip";
            studio.color = new Color(0.6f, 0.65f, 0.7f);
            Size(studio.gameObject, 24f);

            _pause = Column("Duraklatma", 460f);
            Text paused = ProtoUi.Label(_pause.transform, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
            paused.text = "DURAKLATILDI";
            Size(paused.gameObject, 60f);
            Spacer(_pause.transform, 20f);
            MenuButton(_pause.transform, "Devam Et  (Esc)", new Color(0.2f, 0.5f, 0.3f), Resume);
            MenuButton(_pause.transform, "Ayarlar", new Color(0.25f, 0.3f, 0.42f), OpenSettings);
            MenuButton(_pause.transform, "Ana Menü  (oyun sıfırlanır)", new Color(0.35f, 0.3f, 0.22f), BackToMainMenu);
            MenuButton(_pause.transform, "Çıkış", new Color(0.4f, 0.22f, 0.22f), Quit);

            _settings = Column("Ayarlar", 620f);
            Text st = ProtoUi.Label(_settings.transform, 40, FontStyle.Bold, TextAnchor.MiddleCenter);
            st.text = "AYARLAR";
            Size(st.gameObject, 60f);
            Spacer(_settings.transform, 10f);
            SliderRow(_settings.transform, "Fare hassasiyeti", GameSettings.MouseMin, GameSettings.MouseMax, GameSettings.MouseScale,
                GameSettings.SetMouse, v => v.ToString("0.00") + "x");
            SliderRow(_settings.transform, "Ses", 0f, 1f, GameSettings.Volume,
                GameSettings.SetVolume, v => "%" + Mathf.RoundToInt(v * 100f));
            SliderRow(_settings.transform, "Görüş açısı", GameSettings.FovMin, GameSettings.FovMax, GameSettings.Fov,
                GameSettings.SetFov, v => Mathf.RoundToInt(v) + "°");
            _fullscreenLabel = CycleRow(_settings.transform, "Tam ekran", () =>
            {
                GameSettings.SetFullscreen(!GameSettings.Fullscreen);
                RefreshSettingsLabels();
            });
            _qualityLabel = CycleRow(_settings.transform, "Grafik kalitesi", () =>
            {
                GameSettings.SetQuality((GameSettings.Quality + 1) % QualitySettings.names.Length);
                RefreshSettingsLabels();
            });
            Spacer(_settings.transform, 20f);
            MenuButton(_settings.transform, "Geri  (Esc)", new Color(0.3f, 0.3f, 0.35f), CloseSettings);
        }

        private void RefreshSettingsLabels()
        {
            if (_fullscreenLabel != null) _fullscreenLabel.text = GameSettings.Fullscreen ? "Açık" : "Kapalı";
            if (_qualityLabel != null) _qualityLabel.text = QualitySettings.names.Length > 0 ? QualitySettings.names[GameSettings.Quality] : "-";
        }

        // Ortada dikey sütun.
        private GameObject Column(string name, float width)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 0f);
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return go;
        }

        private static Button MenuButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            Button b = ProtoUi.Button(parent, label, color, onClick);
            b.GetComponentInChildren<Text>().fontSize = 24;
            Size(b.gameObject, 58f);
            return b;
        }

        private static void SliderRow(Transform parent, string label, float min, float max, float value,
            System.Action<float> set, System.Func<float, string> format)
        {
            Transform row = Row(parent);
            Text name = ProtoUi.Label(row, 22, FontStyle.Normal, TextAnchor.MiddleLeft);
            name.text = label;
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;

            Slider slider = MakeSlider(row);
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Text shown = ProtoUi.Label(row, 22, FontStyle.Bold, TextAnchor.MiddleRight);
            shown.text = format(value);
            shown.gameObject.AddComponent<LayoutElement>().preferredWidth = 90f;
            slider.onValueChanged.AddListener(v => { set(v); shown.text = format(v); });
        }

        private static Text CycleRow(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            Transform row = Row(parent);
            Text name = ProtoUi.Label(row, 22, FontStyle.Normal, TextAnchor.MiddleLeft);
            name.text = label;
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;
            Button b = ProtoUi.Button(row, "", new Color(0.25f, 0.3f, 0.42f), onClick);
            b.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            return b.GetComponentInChildren<Text>();
        }

        private static Transform Row(Transform parent)
        {
            var row = new GameObject("Satir", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            Size(row, 48f);
            return row.transform;
        }

        // Kodla kaydırıcı: gri zemin, sarı dolgu, beyaz tutamak.
        private static Slider MakeSlider(Transform parent)
        {
            var go = new GameObject("Kaydirici", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            GameObject bg = ProtoUi.Panel(go.transform, "Zemin", new Color(0.2f, 0.21f, 0.25f));
            ProtoUi.Anchor((RectTransform)bg.transform, 0f, 0.38f, 1f, 0.62f, 0f, 0f, 0f, 0f);

            var fillArea = new GameObject("DolguAlani", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            ProtoUi.Anchor((RectTransform)fillArea.transform, 0f, 0.38f, 1f, 0.62f, 0f, 0f, -12f, 0f);
            GameObject fill = ProtoUi.Panel(fillArea.transform, "Dolgu", new Color(1f, 0.8f, 0.3f));
            ProtoUi.Anchor((RectTransform)fill.transform, 0f, 0f, 0f, 1f, 0f, 0f, 12f, 0f);

            var handleArea = new GameObject("TutamakAlani", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            ProtoUi.Anchor((RectTransform)handleArea.transform, 0f, 0f, 1f, 1f, 12f, 0f, -12f, 0f);
            GameObject handle = ProtoUi.Panel(handleArea.transform, "Tutamak", Color.white);
            var hrt = (RectTransform)handle.transform;
            hrt.sizeDelta = new Vector2(24f, 0f);
            hrt.anchorMin = new Vector2(0f, 0.15f);
            hrt.anchorMax = new Vector2(0f, 0.85f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = hrt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static void Spacer(Transform parent, float h)
        {
            var go = new GameObject("Bosluk", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Size(go, h);
        }

        private static void Size(GameObject go, float height)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
