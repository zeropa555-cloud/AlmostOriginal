// ============================================================================
// Almost Original: Fake & Flip Simulator · PatchMinigame.cs
// Mekanik: Kumaş/deri ürün tamiri: bölgeleri incele, yırtığı bul, kayan iğneyle yama at.
// Neden:   Elektronik dışındaki ürünlerin farklı bir tamir hissi olsun diye.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Day;
using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Kumaş/deri ürün tamiri (prototip): sökme yok. Ürünün bölgelerini incele, yırtığı bul, yama at, bitir.
    /// Yama atarken kayan iğneyi yeşilde durdurursan dikiş temiz olur; ıskalarsan özensiz olur (hata sayılır).
    /// Bütün yırtıklar yamalanınca ürün "tamirli" olur. Bulunmamış yırtık varken bitirirsen hata.
    /// RepairMinigame, ürün kumaşsa ([F] Tamir et) buraya yönlendirir.
    /// Arayüz kodla kurulur; sadece tıklayınca yeniden çizilir. İğne Update'te O(1) hareket eder.
    /// </summary>
    public sealed class PatchMinigame : MonoBehaviour
    {
        [SerializeField] private float inspectSeconds = 0.6f;
        [Tooltip("Yama kumaşının fiyatı: orijinal satış fiyatının bu oranı.")]
        [SerializeField] private float patchCostRatio = 0.03f;
        [SerializeField] private int minPatchCost = 30;
        [SerializeField] private float zoneWidth = 0.24f;
        [SerializeField] private float needleSpeed = 0.75f;

        private static readonly string[] ShoeRegions = { "Burun", "Topuk", "Sol yan", "Sağ yan", "Taban kenarı", "Dil" };
        private static readonly string[] BagRegions = { "Ön yüz", "Arka yüz", "Sap", "Kapak", "Alt köşe", "Yan" };
        private static readonly string[] WearRegions = { "Yaka", "Sol kol", "Sağ kol", "Ön", "Arka", "Etek ucu" };

        private sealed class Region
        {
            public string Name;
            public bool Torn;
            public bool Inspected;
            public bool Patched;
            public bool Sloppy;
        }

        private readonly List<Region> _regions = new List<Region>(6);
        private ProductInstance _product;
        private Wallet _wallet;
        private int _mistakes;
        private int _spent;
        private int _patchCost;
        private float _busyUntil;
        private int _busyRegion = -1;
        private int _aligning = -1;
        private float _needle;
        private float _zoneMin, _zoneMax;

        private WorkbenchSession _session;
        private GameObject _panel;
        private Text _title;
        private Text _info;
        private Text _message;
        private RectTransform _content;
        private GameObject _barRoot;
        private RectTransform _zone;
        private RectTransform _needleRt;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            var player = FindAnyObjectByType<FirstPersonController>();
            var interactor = FindAnyObjectByType<Interactor>();
            _session = new WorkbenchSession(player, interactor, 0.55f, 0.35f, 0.35f);
            if (!_session.IsValid)
            {
                Debug.LogError("[PatchMinigame] Oyuncu ya da kamera bulunamadı; yama tamiri kapalı.", this);
                enabled = false;
                return;
            }
            EnsureUiInput();
            BuildUi();
            _panel.SetActive(false);
        }

        // ---------------- Açma / kapama ----------------

        public void Begin(ProductInstance product)
        {
            if (IsOpen || product == null || product.Data == null) return;
            _product = product;
            _mistakes = 0;
            _spent = 0;
            _aligning = -1;
            _busyRegion = -1;
            _patchCost = Mathf.Max(minPatchCost, Mathf.RoundToInt(product.Data.SellOriginal.min * patchCostRatio / 10f) * 10);
            SetupRegions(product);

            IsOpen = true;
            _session.Enter(product.transform);
            _panel.SetActive(true);
            _barRoot.SetActive(false);
            _message.text = "Bölgeleri incele, yırtığı bul.";
            Redraw();
        }

        private void End()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _aligning = -1;
            _busyRegion = -1;
            _product = null;
            _panel.SetActive(false);
            _session.Exit();
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { End(); return; }

            if (_busyRegion >= 0 && Time.time >= _busyUntil) FinishInspect();
            if (_aligning < 0) return;
            _needle = Mathf.PingPong(Time.time * needleSpeed * 2f, 1f);
            _needleRt.anchorMin = new Vector2(_needle, 0f);
            _needleRt.anchorMax = new Vector2(_needle, 1f);
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) StopNeedle();
        }

        private void LateUpdate()
        {
            if (IsOpen) _session.Tick(Time.deltaTime);
        }

        // ---------------- Kurallar ----------------

        private void SetupRegions(ProductInstance product)
        {
            string type = product.Data.ProductType;
            string[] names = type.IndexOf("ayakkabı", System.StringComparison.OrdinalIgnoreCase) >= 0 ? ShoeRegions
                : type.IndexOf("çanta", System.StringComparison.OrdinalIgnoreCase) >= 0 ? BagRegions
                : WearRegions;
            _regions.Clear();
            for (int i = 0; i < names.Length; i++) _regions.Add(new Region { Name = names[i] });

            // Hasar arttıkça yırtık sayısı artar (1-3).
            int tears = product.Damage < 0.45f ? 1 : product.Damage < 0.75f ? 2 : 3;
            for (int placed = 0, guard = 0; placed < tears && guard < 50; guard++)
            {
                Region r = _regions[Random.Range(0, _regions.Count)];
                if (r.Torn) continue;
                r.Torn = true;
                placed++;
            }
        }

        private bool Busy => _busyRegion >= 0 || _aligning >= 0;

        private void Inspect(int i)
        {
            if (Busy) return;
            _busyRegion = i;
            _busyUntil = Time.time + inspectSeconds;
            _message.text = "İnceleniyor: " + _regions[i].Name + " ...";
            Redraw();
        }

        private void FinishInspect()
        {
            Region r = _regions[_busyRegion];
            _busyRegion = -1;
            r.Inspected = true;
            _message.text = r.Torn ? "<color=#ff8a65>" + r.Name + ": YIRTIK var!</color> Yama at." : r.Name + ": sağlam.";
            Redraw();
        }

        private void StartPatch(int i)
        {
            if (Busy) return;
            if (_wallet == null || !_wallet.TrySpend(_patchCost))
            {
                _message.text = "<color=#ff8a65>Paran yetmiyor: yama " + MoneyFormat.Format(_patchCost) + "</color>";
                return;
            }
            _spent += _patchCost;
            _aligning = i;
            float center = Random.Range(zoneWidth * 0.5f + 0.05f, 0.95f - zoneWidth * 0.5f);
            _zoneMin = center - zoneWidth * 0.5f;
            _zoneMax = center + zoneWidth * 0.5f;
            _zone.anchorMin = new Vector2(_zoneMin, 0f);
            _zone.anchorMax = new Vector2(_zoneMax, 1f);
            _barRoot.SetActive(true);
            _message.text = "Dik: " + _regions[i].Name + " — iğne yeşildeyken DURDUR'a bas (ya da Boşluk).";
            Redraw();
        }

        private void StopNeedle()
        {
            if (_aligning < 0) return;
            Region r = _regions[_aligning];
            _aligning = -1;
            _barRoot.SetActive(false);
            bool hit = _needle >= _zoneMin && _needle <= _zoneMax;
            r.Patched = true;
            r.Sloppy = !hit;
            if (!hit) _mistakes++;
            _message.text = hit ? "<color=#66bb6a>" + r.Name + " temiz yamalandı.</color>"
                                : "<color=#ffd54f>" + r.Name + " yamalandı ama dikiş özensiz oldu.</color>";
            Redraw();
        }

        private void Finish()
        {
            if (Busy) return;
            for (int i = 0; i < _regions.Count; i++)
            {
                if (!_regions[i].Torn || _regions[i].Patched) continue;
                _mistakes++;
                _message.text = "<color=#ff8a65>Hâlâ yamalanmamış bir yırtık var. Bölgeleri incele.</color>";
                return;
            }
            ProductInstance product = _product;
            product.SetCondition(ProductCondition.Tamirli);
            DayStats.Record(DayStats.Kind.TamirEdildi);
            Debug.Log($"[Yama] {product.DisplayName} tamir edildi. Harcanan: {MoneyFormat.Format(_spent)}, hata: {_mistakes}");
            End();
        }

        // ---------------- Arayüz ----------------

        private void Redraw()
        {
            ProtoUi.Clear(_content);
            if (_product == null) return;
            _title.text = "YAMA TAMİRİ: " + _product.DisplayName + "  (" + _product.ConditionLabel() + ")";
            _info.text = "Sökmek yok: bölgeleri incele, yırtığı bul, yama at (" + MoneyFormat.Format(_patchCost) +
                         "), bitince BİTİR. Iskalarsan dikiş özensiz olur.";

            for (int i = 0; i < _regions.Count; i++)
            {
                Region r = _regions[i];
                var row = Row(40f);
                Text label = ProtoUi.Label(row, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
                label.text = r.Name;
                label.gameObject.AddComponent<LayoutElement>().preferredWidth = 170f;

                Text status = ProtoUi.Label(row, 19, FontStyle.Normal, TextAnchor.MiddleLeft);
                status.text = !r.Inspected ? "<color=#90a4ae>?</color>"
                    : !r.Torn ? "<color=#81c784>sağlam</color>"
                    : !r.Patched ? "<color=#ff6e40>YIRTIK</color>"
                    : r.Sloppy ? "<color=#ffd54f>yamalı (özensiz)</color>" : "<color=#81c784>yamalı</color>";
                status.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;

                int index = i;
                if (!r.Inspected)
                    AddButton(row, "İncele", new Color(0.25f, 0.4f, 0.6f), () => Inspect(index));
                else if (r.Torn && !r.Patched)
                    AddButton(row, "Yama at", new Color(0.6f, 0.35f, 0.15f), () => StartPatch(index));
            }
            var finishRow = Row(46f);
            Button finish = ProtoUi.Button(finishRow, "BİTİR", new Color(0.2f, 0.55f, 0.3f), Finish);
            finish.interactable = !Busy;
            finish.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private void AddButton(Transform row, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            Button b = ProtoUi.Button(row, label, color, onClick);
            b.interactable = !Busy;
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;
        }

        private Transform Row(float height)
        {
            var row = new GameObject("Satir", typeof(RectTransform));
            row.transform.SetParent(_content, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            row.AddComponent<LayoutElement>().minHeight = height;
            return row.transform;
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
            _panel = ProtoUi.Panel(transform, "YamaPaneli", new Color(0.06f, 0.07f, 0.09f, 0.92f));
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(640f, -170f);
            rt.anchoredPosition = new Vector2(-30f, -45f); // Üstteki para/şüphe göstergesinin altında başlasın.

            _title = ProtoUi.Label(_panel.transform, 24, FontStyle.Bold, TextAnchor.UpperLeft);
            ProtoUi.Anchor(_title.rectTransform, 0f, 1f, 1f, 1f, 22f, -56f, -22f, -16f);
            _info = ProtoUi.Label(_panel.transform, 17, FontStyle.Normal, TextAnchor.UpperLeft);
            _info.color = new Color(0.75f, 0.8f, 0.85f);
            ProtoUi.Anchor(_info.rectTransform, 0f, 1f, 1f, 1f, 22f, -112f, -22f, -58f);

            var content = new GameObject("Icerik", typeof(RectTransform));
            content.transform.SetParent(_panel.transform, false);
            _content = (RectTransform)content.transform;
            ProtoUi.Anchor(_content, 0f, 0f, 1f, 1f, 22f, 230f, -22f, -120f);
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;

            _barRoot = new GameObject("Dikis", typeof(RectTransform));
            _barRoot.transform.SetParent(_panel.transform, false);
            ProtoUi.Anchor((RectTransform)_barRoot.transform, 0f, 0f, 1f, 0f, 22f, 160f, -22f, 220f);
            GameObject bar = ProtoUi.Panel(_barRoot.transform, "Cubuk", new Color(0.25f, 0.25f, 0.28f));
            ProtoUi.Anchor((RectTransform)bar.transform, 0f, 0f, 0.72f, 1f, 0f, 0f, 0f, 0f);
            GameObject zone = ProtoUi.Panel(bar.transform, "YesilBolge", new Color(0.3f, 0.75f, 0.4f));
            _zone = (RectTransform)zone.transform;
            _zone.offsetMin = _zone.offsetMax = Vector2.zero;
            GameObject needle = ProtoUi.Panel(bar.transform, "Igne", Color.white);
            _needleRt = (RectTransform)needle.transform;
            _needleRt.offsetMin = new Vector2(-3f, 0f);
            _needleRt.offsetMax = new Vector2(3f, 0f);
            Button stop = ProtoUi.Button(_barRoot.transform, "DURDUR", new Color(0.65f, 0.35f, 0.15f), StopNeedle);
            ProtoUi.Anchor((RectTransform)stop.transform, 0.75f, 0f, 1f, 1f, 0f, 0f, 0f, 0f);

            _message = ProtoUi.Label(_panel.transform, 20, FontStyle.Normal, TextAnchor.UpperLeft);
            _message.color = new Color(1f, 0.85f, 0.45f);
            ProtoUi.Anchor(_message.rectTransform, 0f, 0f, 1f, 0f, 22f, 70f, -22f, 155f);

            Button quit = ProtoUi.Button(_panel.transform, "Vazgeç (Esc)", new Color(0.35f, 0.25f, 0.25f), End);
            ProtoUi.Anchor((RectTransform)quit.transform, 0.6f, 0f, 1f, 0f, 0f, 16f, -22f, 60f);
        }
    }
}
