// ============================================================================
// Almost Original: Fake & Flip Simulator · DayCycle.cs
// Mekanik: Gün döngüsü: saat 09:00'dan gece 02:00'ye akar (~12 dk), güneş batar; kepenkle ya da
//          saat dolunca gün biter, gün sonu özeti (gelir, gider, net) gösterilir.
// Neden:   Simülasyonun ritmini kurmak: her gün al → tamir et / çakma yap → sat döngüsü bir kez
//          döner ve oyuncu sonucunu görür.
// ============================================================================

using AlmostOriginal.Economy;
using AlmostOriginal.Player;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Day
{
    /// <summary>
    /// Gün döngüsü v0 (prototip): saat 09:00'dan gece 02:00'ye akar (gerçek ~12 dakika; akşam güneş batar, gece karanlık). Sol üstte "Gün 1 · 14:35".
    /// Gün, kapıdaki kepenk düğmesiyle ya da saat 02:00 olunca biter → gün sonu özeti (gelir, gider, net, yapılanlar).
    /// "Ertesi gün" ile sayaçlar sıfırlanır, saat başa döner, satıcı yeni mal getirir.
    /// Açık bir ekran varken (tamir, ilan...) gün bitmez; ekran kapanınca biter.
    /// Kare başına iş: saat ilerletme; HUD yazısı sadece dakika değişince güncellenir.
    /// </summary>
    public sealed class DayCycle : MonoBehaviour
    {
        [SerializeField] private int startHour = 9;
        [Tooltip("Kapanış saati; 24'ün üstü ertesi gün demek (26 = gece 02:00).")]
        [SerializeField] private int closeHour = 26;
        [Tooltip("Bir oyun gününün gerçek süresi (saniye). 17 saatlik gün ~12 dakika.")]
        [SerializeField] private float dayLengthSeconds = 740f;

        // Eğriler gün içindeki ilerlemeye göre: 0 = 09:00, 1 = 02:00 (17 saat). 0.62 ≈ 19:30 gün batımı, 0.7 ≈ 21:00 gece.
        // Güneş gerçekten ufkun altına iner: Unity'nin procedural gökyüzü buna göre kendiliğinden kızarır ve kararır.
        [Header("Güneş")]
        [SerializeField] private Gradient sunTint = DefaultSunColor();
        [SerializeField] private AnimationCurve sunPower = new AnimationCurve(
            new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1.15f), new Keyframe(0.55f, 0.85f),
            new Keyframe(0.62f, 0.35f), new Keyframe(0.66f, 0f), new Keyframe(1f, 0f));
        [Tooltip("Güneş yüksekliği (derece). Eksi = ufkun altında (gece).")]
        [SerializeField] private AnimationCurve sunArc = new AnimationCurve(
            new Keyframe(0f, 18f), new Keyframe(0.3f, 62f), new Keyframe(0.62f, 2f), new Keyframe(0.68f, -10f), new Keyframe(1f, -35f));
        [Tooltip("Güneş gün boyunca doğudan batıya bu kadar döner (derece).")]
        [SerializeField] private float sunSweepDegrees = 140f;

        [Header("Ay ve gece")]
        [SerializeField] private Color moonColor = new Color(0.55f, 0.65f, 1f);
        [SerializeField] private AnimationCurve moonLight = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.62f, 0f), new Keyframe(0.72f, 0.32f), new Keyframe(1f, 0.28f));
        [Tooltip("Gökyüzündeki ayın uzaklığı ve boyu (metre). Gece sis azalır ki ay görünsün.")]
        [SerializeField] private float moonDistanceM = 150f;
        [SerializeField] private float moonSizeM = 9f;
        [SerializeField] private Color moonDiscColor = new Color(0.92f, 0.94f, 1f);
        [SerializeField] private AnimationCurve ambientPower = new AnimationCurve(
            new Keyframe(0f, 0.9f), new Keyframe(0.3f, 1f), new Keyframe(0.6f, 0.75f),
            new Keyframe(0.7f, 0.25f), new Keyframe(1f, 0.15f));
        [Tooltip("Gökyüzü parlaklığı (procedural gökyüzünün Exposure'ı).")]
        [SerializeField] private AnimationCurve skyExposure = new AnimationCurve(
            new Keyframe(0f, 1.2f), new Keyframe(0.3f, 1.3f), new Keyframe(0.6f, 1f), new Keyframe(0.7f, 0.35f), new Keyframe(1f, 0.2f));
        [SerializeField] private Gradient fogTint = DefaultFogColor();
        [SerializeField] private AnimationCurve fogPower = new AnimationCurve(
            new Keyframe(0f, 0.012f), new Keyframe(0.6f, 0.01f), new Keyframe(0.72f, 0.003f), new Keyframe(1f, 0.003f));

        // Test için saat hızı: F1 = x1, F2 = x5, F3 = x20 (sadece saat; oyunun geri kalanı normal hızda).
        private static readonly float[] DebugSpeeds = { 1f, 5f, 20f };
        private float _speed = 1f;

        private int _day = 1;
        private float _minutes; // Gün başından beri geçen oyun dakikası.
        private int _shownMinute = -1;
        private bool _endPending;
        private string _endReason;
        private int _lastBalance;

        private Light _sun;
        private Light _moon;
        private Transform _moonDisc;
        private Renderer _moonRenderer;
        private Transform _camera;
        private LightShadows _sunShadows = LightShadows.Soft;
        private float _sunYaw;
        private Material _sky;
        private int _lastGiBucket = -1;
        private Wallet _wallet;
        private Reputation _reputation;
        private VendorStall[] _vendors;
        private FirstPersonController _player;
        private Text _clock;
        private GameObject _summary;
        private Text _summaryText;

        public int Day => _day;
        /// <summary>Oyun saati (ör. 14.5 = 14:30; gece yarısından sonra 24 üstü).</summary>
        public float Hour => startHour + _minutes / 60f;
        public bool SummaryOpen => _summary != null && _summary.activeSelf;

        private float DayLengthMinutes => (closeHour - startHour) * 60f;

        private void Awake()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            _reputation = FindAnyObjectByType<Reputation>();
            _vendors = FindObjectsByType<VendorStall>(FindObjectsSortMode.None); // Bit pazarındaki bütün tezgâhlar.
            _player = FindAnyObjectByType<FirstPersonController>();
            _sun = RenderSettings.sun != null ? RenderSettings.sun : FindDirectionalLight();
            if (_sun != null)
            {
                _sunYaw = _sun.transform.eulerAngles.y;
                _sunShadows = _sun.shadows;
                RenderSettings.sun = _sun; // Procedural gökyüzü güneşin yönüne bakar.
            }
            SetupNight();
            EnsureUiInput();
            BuildUi();
            _summary.SetActive(false);
        }

        private void OnEnable()
        {
            if (_wallet == null) return;
            _lastBalance = _wallet.Balance;
            _wallet.Changed += OnMoneyChanged;
        }

        private void OnDisable()
        {
            if (_wallet != null) _wallet.Changed -= OnMoneyChanged;
        }

        private void Start()
        {
            if (_wallet != null) _lastBalance = _wallet.Balance; // Cüzdan Awake'te başlangıç parasını kurar.
            DayStats.Reset();
            RefreshClock();
            ApplyLighting();
        }

        private void OnMoneyChanged(int balance)
        {
            DayStats.AddMoneyDelta(balance - _lastBalance);
            _lastBalance = balance;
        }

        private void Update()
        {
            if (SummaryOpen) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ReadDebugSpeed();
#endif
            if (!_endPending)
            {
                _minutes += DayLengthMinutes / dayLengthSeconds * _speed * Time.deltaTime;
                if (_minutes >= DayLengthMinutes)
                {
                    _minutes = DayLengthMinutes;
                    EndDay("Saat " + (closeHour % 24).ToString("00") + ":00 oldu, dükkân kapandı.");
                }
                RefreshClock();
                ApplyLighting();
            }
            // Bir ekran açıksa gün sonu, ekran kapanınca gelir.
            if (_endPending && (_player == null || !_player.InputLocked)) ShowSummary();
        }

        private void ReadDebugSpeed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            int index = keyboard.f1Key.wasPressedThisFrame ? 0 : keyboard.f2Key.wasPressedThisFrame ? 1 : keyboard.f3Key.wasPressedThisFrame ? 2 : -1;
            if (index < 0 || Mathf.Approximately(_speed, DebugSpeeds[index])) return;
            _speed = DebugSpeeds[index];
            _shownMinute = -1; // Saat yazısındaki hız etiketi güncellensin.
            RefreshClock();
        }

        /// <summary>Günü bitirir (kepenk ya da saat). Açık ekran varsa kapanınca özet çıkar.</summary>
        public void EndDay(string reason)
        {
            if (SummaryOpen || _endPending) return;
            _endPending = true;
            _endReason = reason;
        }

        private void ShowSummary()
        {
            _endPending = false;
            int net = DayStats.Income - DayStats.Spending;
            string netColor = net >= 0 ? "#66bb6a" : "#ff8a65";
            _summaryText.text =
                "<b>GÜN " + _day + " SONU</b>\n" + _endReason + "\n\n" +
                "Gelir:   <color=#66bb6a>" + MoneyFormat.Format(DayStats.Income) + "</color>\n" +
                "Gider:   <color=#ff8a65>" + MoneyFormat.Format(DayStats.Spending) + "</color>\n" +
                "Net:     <color=" + netColor + ">" + (net >= 0 ? "+" : "-") + MoneyFormat.Format(Mathf.Abs(net)) + "</color>\n" +
                "Kasa:    " + MoneyFormat.Format(_wallet != null ? _wallet.Balance : 0) + "\n\n" +
                "Satılan ürün: " + DayStats.Count(DayStats.Kind.Satildi) +
                "    Tamir: " + DayStats.Count(DayStats.Kind.TamirEdildi) +
                "    Çakma: " + DayStats.Count(DayStats.Kind.CakmaUretildi) + "\n" +
                "Söküm: " + DayStats.Count(DayStats.Kind.Sokuldu) +
                "    Yoklama: " + DayStats.Count(DayStats.Kind.Yoklandi) + "\n\n" +
                (_reputation != null
                    ? "Şüphe %" + Mathf.RoundToInt(_reputation.Suspicion) + "   ·   Ün %" + Mathf.RoundToInt(_reputation.Fame)
                    : "");
            _summary.SetActive(true);
            if (_player != null) _player.InputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log($"[Gün] Gün {_day} bitti: gelir {DayStats.Income}, gider {DayStats.Spending}");
        }

        private void NextDay()
        {
            _summary.SetActive(false);
            _day++;
            _minutes = 0f;
            _shownMinute = -1;
            DayStats.Reset();
            if (_vendors != null)
                for (int i = 0; i < _vendors.Length; i++) if (_vendors[i] != null) _vendors[i].NewDay();
            if (_player != null) _player.InputLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            RefreshClock();
            ApplyLighting();
        }

        // Gün ilerledikçe güneşin rengi, şiddeti, yüksekliği ve ortam ışığı. O(1).
        // Ay ışığı, gökyüzü malzemesinin kopyası ve sis. Sahnedeki asset değişmesin diye gökyüzü kopyalanır.
        private void SetupNight()
        {
            var moonGo = new GameObject("Ay (gece ışığı)");
            moonGo.transform.SetParent(transform, false);
            _moon = moonGo.AddComponent<Light>();
            _moon.type = LightType.Directional;
            _moon.shadows = LightShadows.None; // URP'de gölgeyi ana ışık (güneş) atar; ay sadece aydınlatır.
            _moon.color = moonColor;
            _moon.intensity = 0f;
            _moon.enabled = false;

            if (RenderSettings.skybox != null)
            {
                _sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            // Gökyüzünde görünen ay: ışıksız (kendi parlayan) küre, kameranın etrafında ay ışığı yönünde durur.
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            disc.name = "Ay (gökyüzü)";
            Destroy(disc.GetComponent<Collider>());
            _moonDisc = disc.transform;
            _moonDisc.SetParent(transform, false);
            _moonDisc.localScale = Vector3.one * moonSizeM;
            _moonRenderer = disc.GetComponent<Renderer>();
            _moonRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _moonRenderer.receiveShadows = false;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var mat = new Material(unlit);
                mat.SetColor("_BaseColor", moonDiscColor);
                _moonRenderer.sharedMaterial = mat;
            }
            _moonRenderer.enabled = false;
            Camera cam = Camera.main;
            _camera = cam != null ? cam.transform : null;
        }

        // Ay kameranın arkasında kalmasın diye her karede kameraya göre yerleşir. O(1).
        private void LateUpdate()
        {
            if (_moonDisc == null || !_moonRenderer.enabled || _camera == null) return;
            _moonDisc.position = _camera.position - _moon.transform.forward * moonDistanceM;
        }

        private void OnDestroy()
        {
            if (_sky != null) Destroy(_sky);
            if (_moonRenderer != null && _moonRenderer.sharedMaterial != null) Destroy(_moonRenderer.sharedMaterial);
        }

        // Gün ilerledikçe güneş (yay çizer, akşam batar), ay, gökyüzü parlaklığı, ortam ışığı ve sis. O(1);
        // ortam ışığının gökyüzünden yeniden hesaplanması sadece her yarım oyun saatinde bir.
        private void ApplyLighting()
        {
            float t = Mathf.Clamp01(_minutes / DayLengthMinutes);
            RenderSettings.ambientIntensity = ambientPower.Evaluate(t);
            RenderSettings.fogColor = fogTint.Evaluate(t);
            RenderSettings.fogDensity = fogPower.Evaluate(t);
            if (_sky != null && _sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", skyExposure.Evaluate(t));

            if (_sun != null)
            {
                float power = sunPower.Evaluate(t);
                _sun.color = sunTint.Evaluate(t);
                _sun.intensity = power;
                // Güneş açık kalır (gökyüzü ona göre kararır) ama ufkun altındayken gölge atmaz.
                _sun.shadows = power > 0.01f ? _sunShadows : LightShadows.None;
                float yaw = _sunYaw - sunSweepDegrees * 0.5f + sunSweepDegrees * Mathf.Clamp01(t / 0.66f);
                _sun.transform.rotation = Quaternion.Euler(sunArc.Evaluate(t), yaw, 0f);
            }
            if (_moon != null)
            {
                float moon = moonLight.Evaluate(t);
                _moon.intensity = moon;
                _moon.enabled = moon > 0.01f;
                // Ay akşam doğudan yükselir, gece boyunca yavaşça yükselir.
                float moonT = Mathf.InverseLerp(0.62f, 1f, t);
                _moon.transform.rotation = Quaternion.Euler(Mathf.Lerp(12f, 55f, moonT), _sunYaw + 180f - 40f + 60f * moonT, 0f);
                if (_moonRenderer != null) _moonRenderer.enabled = moon > 0.02f;
            }

            int bucket = Mathf.FloorToInt(_minutes / 30f);
            if (bucket != _lastGiBucket)
            {
                _lastGiBucket = bucket;
                DynamicGI.UpdateEnvironment();
            }
        }

        private static Light FindDirectionalLight()
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++) if (lights[i].type == LightType.Directional) return lights[i];
            return null;
        }

        private static Gradient DefaultFogColor()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.75f, 0.8f, 0.85f), 0f),
                    new GradientColorKey(new Color(0.78f, 0.84f, 0.9f), 0.3f),
                    new GradientColorKey(new Color(0.85f, 0.6f, 0.45f), 0.6f),
                    new GradientColorKey(new Color(0.08f, 0.1f, 0.18f), 0.72f),
                    new GradientColorKey(new Color(0.05f, 0.06f, 0.12f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private static Gradient DefaultSunColor()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.82f, 0.62f), 0f),
                    new GradientColorKey(new Color(1f, 0.97f, 0.92f), 0.45f),
                    new GradientColorKey(new Color(1f, 0.6f, 0.3f), 0.58f),
                    new GradientColorKey(new Color(0.6f, 0.45f, 0.6f), 0.65f),
                    new GradientColorKey(new Color(0.45f, 0.55f, 0.85f), 0.75f),
                    new GradientColorKey(new Color(0.4f, 0.5f, 0.8f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        // Yazı sadece oyun dakikası değişince yeniden kurulur.
        private void RefreshClock()
        {
            int minute = Mathf.FloorToInt(_minutes);
            if (minute == _shownMinute) return;
            _shownMinute = minute;
            int total = startHour * 60 + minute;
            int h = (total / 60) % 24, m = total % 60;
            bool late = total / 60 >= closeHour - 1;
            _clock.text = "Gün " + _day + "  ·  " + (late ? "<color=#ffab40>" : "") + h.ToString("00") + ":" + m.ToString("00") + (late ? "</color>" : "") +
                          (_speed > 1f ? "   <color=#80deea>x" + _speed.ToString("0") + "</color>" : "");
        }

        private void EnsureUiInput()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildUi()
        {
            _clock = ProtoUi.Label(transform, 26, FontStyle.Bold, TextAnchor.MiddleLeft);
            ProtoUi.Anchor(_clock.rectTransform, 0f, 1f, 0f, 1f, 30f, -70f, 420f, -24f);

            _summary = ProtoUi.Panel(transform, "GunSonu", new Color(0.07f, 0.08f, 0.1f, 0.97f));
            var rt = (RectTransform)_summary.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(620f, 520f);
            _summaryText = ProtoUi.Label(_summary.transform, 22, FontStyle.Normal, TextAnchor.UpperLeft);
            ProtoUi.Anchor(_summaryText.rectTransform, 0f, 0f, 1f, 1f, 30f, 84f, -30f, -26f);
            Button next = ProtoUi.Button(_summary.transform, "Ertesi gün  →", new Color(0.2f, 0.5f, 0.35f), NextDay);
            ProtoUi.Anchor((RectTransform)next.transform, 0.3f, 0f, 0.7f, 0f, 0f, 20f, 0f, 68f);
        }
    }
}
