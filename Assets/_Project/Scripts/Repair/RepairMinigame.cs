// ============================================================================
// Almost Original: Fake & Flip Simulator · RepairMinigame.cs
// Mekanik: Tamir mini oyunu: ölçü aletiyle arızalı parçayı bul, dıştan içe sök, yenisini al, ters
//          sırayla geri tak.
// Neden:   Tamiri bir tuşa basmak değil, mantıklı bir sıra olarak oynatmak için.
// ============================================================================

using System.Collections;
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
    /// Tamir mini oyunu (prototip, gri kutu arayüz):
    /// 1) Test et: ölçü aletiyle arızalı parçayı bul.
    /// 2) Sök: arızalı parçaya ulaşana kadar dıştan içe sök (sadece en dıştaki parça sökülebilir).
    /// 3) Değiştir: arızalı parçanın yenisini parayla al.
    /// 4) Tak: sökülenleri ters sırayla geri tak (yanlış sıra = uyarı).
    /// 5) Çalıştır: içeride arızalı parça kalmadıysa ürün "tamirli" olur.
    /// Parça sırası (dıştan içe) ürün dosyasındaki Parts listesinin sırasıdır; Inspector'dan değiştirilebilir.
    /// Arayüz kod ile kurulur; satırlar sadece tıklayınca yeniden çizilir (soğuk yol).
    /// </summary>
    public sealed class RepairMinigame : MonoBehaviour
    {
        [Header("Süreler (saniye)")]
        [SerializeField] private float testSeconds = 0.7f;
        [SerializeField] private float removeSeconds = 0.5f;
        [SerializeField] private float installSeconds = 0.5f;

        [Header("Ekonomi")]
        [Tooltip("Yeni parça fiyatı = orijinal satış fiyatının (alt sınır) bu oranı.")]
        [SerializeField] private float partCostRatio = 0.06f;
        [SerializeField] private int minPartCost = 50;

        [Header("Kamera")]
        [SerializeField] private float cameraHeightM = 0.55f;
        [SerializeField] private float cameraBackM = 0.35f;
        [SerializeField] private float cameraMoveSeconds = 0.35f;

        private sealed class PartState
        {
            public string Name;
            public bool Faulty;
            public bool Tested;
            public bool Removed;
            public bool Replaced;
            public bool FakeReplacement;
            public int Cost;
        }

        private readonly List<PartState> _parts = new List<PartState>(8);
        private ProductInstance _product;
        private PatchMinigame _patch;
        private bool _busy;
        private int _mistakes;
        private int _spent;

        private FirstPersonController _player;
        private Interactor _interactor;
        private Wallet _wallet;
        private Transform _cam;
        private Vector3 _savedCamLocalPos;
        private Quaternion _savedCamLocalRot;
        private Vector3 _camFromPos, _camToPos;
        private Quaternion _camFromRot, _camToRot;
        private float _camT;

        private GameObject _panel;
        private Text _title;
        private Text _steps;
        private Text _message;
        private Text _partInfo;
        private int _focus = -1; // Açıklaması gösterilen parça.
        private RectTransform _list;
        private Font _font;

        public bool IsOpen => _product != null;

        private void Awake()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            _interactor = FindAnyObjectByType<Interactor>();
            _wallet = FindAnyObjectByType<Wallet>();
            if (_interactor != null && _interactor.ViewTransform != null) _cam = _interactor.ViewTransform;
            if (_player == null || _interactor == null || _cam == null)
            {
                Debug.LogError("[RepairMinigame] Oyuncu, Interactor ya da kamera bulunamadı; tamir kapalı.", this);
                enabled = false;
                return;
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureUiInput();
            BuildUi();
            _panel.SetActive(false);

            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++) AttachAction(all[i]);
            ProductRegistry.Registered += AttachAction;
        }

        private void OnDestroy() => ProductRegistry.Registered -= AttachAction;

        private void AttachAction(ProductInstance product)
        {
            if (product == null) return;
            var action = product.GetComponent<RepairAction>();
            if (action == null) action = product.gameObject.AddComponent<RepairAction>();
            action.Init(this);
        }

        // ---------------- Açma / kapama ----------------

        public void Begin(ProductInstance product)
        {
            if (IsOpen || product == null || product.Data == null) return;
            // Kumaş/deri ürünler sökülmez: yırtığı bulup yama atılır (ayrı mini oyun).
            if (product.Data.IsTextile)
            {
                if (_patch == null) _patch = FindAnyObjectByType<PatchMinigame>();
                if (_patch != null && !_patch.IsOpen) _patch.Begin(product);
                else if (_patch == null) Debug.LogError("[RepairMinigame] PatchMinigame bulunamadı; sahneyi kurucuyla güncelle.", this);
                return;
            }
            _product = product;
            _mistakes = 0;
            _spent = 0;
            _busy = false;
            _focus = -1;
            SetupParts(product);

            _player.InputLocked = true;
            _interactor.ClearPrompt();
            _interactor.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Kamera ürünün üstüne, oyuncunun baktığı yönden yaklaşır.
            _savedCamLocalPos = _cam.localPosition;
            _savedCamLocalRot = _cam.localRotation;
            Vector3 flatForward = Vector3.ProjectOnPlane(_cam.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = _cam.up;
            flatForward.Normalize();
            Vector3 focus = product.transform.position + Vector3.up * 0.05f;
            _camFromPos = _cam.position;
            _camFromRot = _cam.rotation;
            _camToPos = focus + Vector3.up * cameraHeightM - flatForward * cameraBackM;
            _camToRot = Quaternion.LookRotation(focus - _camToPos, Vector3.up);
            _camT = 0f;

            _title.text = "TAMİR: " + product.Data.DisplayName + "  (" + product.ConditionLabel() + ")";
            SetMessage("Önce ölçü aletiyle parçaları test et, arızalıyı bul.");
            _panel.SetActive(true);
            Redraw();
        }

        private void End()
        {
            if (!IsOpen) return;
            _product = null;
            StopAllCoroutines();
            _busy = false;
            _panel.SetActive(false);
            _cam.localPosition = _savedCamLocalPos;
            _cam.localRotation = _savedCamLocalRot;
            _player.InputLocked = false;
            _interactor.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_product == null) { End(); return; }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Cancel();
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            _camT = Mathf.Min(1f, _camT + Time.deltaTime / Mathf.Max(0.01f, cameraMoveSeconds));
            float t = Mathf.SmoothStep(0f, 1f, _camT);
            _cam.SetPositionAndRotation(Vector3.Lerp(_camFromPos, _camToPos, t), Quaternion.Slerp(_camFromRot, _camToRot, t));
        }

        private void Cancel()
        {
            // Yarım kalan tamir kaydedilmez: ürün bozuk kalır, harcanan para geri gelmez.
            End();
        }

        // ---------------- Kurallar ----------------

        private void SetupParts(ProductInstance product)
        {
            _parts.Clear();
            ProductPart[] source = product.Data.Parts;
            int cost = Mathf.Max(minPartCost, Mathf.RoundToInt(product.Data.SellOriginal.min * partCostRatio / 10f) * 10);
            for (int i = 0; i < source.Length; i++)
            {
                _parts.Add(new PartState { Name = source[i].name, Cost = cost });
            }
            if (_parts.Count == 0) return;

            // Hasar arttıkça arızalı parça sayısı artar (1-3), ama hiçbir zaman bütün parçalar değil.
            int faultyCount = product.Damage < 0.45f ? 1 : product.Damage < 0.75f ? 2 : 3;
            faultyCount = Mathf.Clamp(faultyCount, 1, Mathf.Max(1, _parts.Count - 1));
            for (int placed = 0, guard = 0; placed < faultyCount && guard < 50; guard++)
            {
                PartState p = _parts[Random.Range(0, _parts.Count)];
                if (p.Faulty) continue;
                p.Faulty = true;
                placed++;
            }
        }

        // En dıştaki takılı parça (sökülebilecek tek parça). Yoksa -1.
        private int OutermostInstalled()
        {
            for (int i = 0; i < _parts.Count; i++) if (!_parts[i].Removed) return i;
            return -1;
        }

        // Geri takılacak sıradaki parça: sökülenlerin en içtekisi. Yoksa -1.
        private int NextToInstall()
        {
            for (int i = _parts.Count - 1; i >= 0; i--) if (_parts[i].Removed) return i;
            return -1;
        }

        private void OnTest(int i)
        {
            if (_busy) return;
            _focus = i;
            StartCoroutine(Work(testSeconds, "Ölçülüyor: " + _parts[i].Name + " ...", () =>
            {
                _parts[i].Tested = true;
                SetMessage(_parts[i].Faulty ? _parts[i].Name + " ARIZALI! Ona ulaşana kadar sök." : _parts[i].Name + " sağlam.");
            }));
        }

        private void OnRemove(int i)
        {
            if (_busy) return;
            if (i != OutermostInstalled())
            {
                Mistake("Önce dıştaki parçayı sökmelisin: " + _parts[OutermostInstalled()].Name);
                return;
            }
            _focus = i;
            StartCoroutine(Work(removeSeconds, "Sökülüyor: " + _parts[i].Name + " ...", () =>
            {
                _parts[i].Removed = true;
                SetMessage(_parts[i].Faulty ? _parts[i].Name + " söküldü. Arızalı: yenisini al ya da stoktan tak." : _parts[i].Name + " söküldü.");
            }));
        }

        private void OnReplace(int i)
        {
            if (_busy) return;
            PartState p = _parts[i];
            if (_wallet == null || !_wallet.TrySpend(p.Cost))
            {
                SetMessage("Paran yetmiyor: yeni " + p.Name + " " + MoneyFormat.Format(p.Cost));
                return;
            }
            _spent += p.Cost;
            p.Faulty = false;
            p.Replaced = true;
            p.Tested = true;
            SetMessage("Yeni " + p.Name + " alındı (" + MoneyFormat.Format(p.Cost) + "). Şimdi ters sırayla geri tak.");
            Redraw();
        }

        // Stoktaki parçayla değiştir (bedava). Sahte parça takılırsa ürün "tamirli (sahte parça)" olur, daha ucuza gider.
        private void OnUseStock(int i, bool fake)
        {
            if (_busy) return;
            PartState p = _parts[i];
            if (!PartStock.TryTake(_product.Data, p.Name, fake))
            {
                SetMessage("Stokta yok: " + p.Name);
                Redraw();
                return;
            }
            p.Faulty = false;
            p.Replaced = true;
            p.FakeReplacement = fake;
            p.Tested = true;
            SetMessage("Stoktan " + (fake ? "SAHTE " : "orijinal ") + p.Name + " takıldı. Şimdi ters sırayla geri tak.");
            Redraw();
        }

        private void OnInstall(int i)
        {
            if (_busy) return;
            if (_parts[i].Faulty)
            {
                Mistake(_parts[i].Name + " arızalı; önce değiştir.");
                return;
            }
            _focus = i;
            int next = NextToInstall();
            if (i != next)
            {
                Mistake("Yanlış sıra! Önce " + _parts[next].Name + " takılmalı.");
                return;
            }
            StartCoroutine(Work(installSeconds, "Takılıyor: " + _parts[i].Name + " ...", () =>
            {
                _parts[i].Removed = false;
                SetMessage(NextToInstall() < 0 ? "Hepsi takıldı. Çalıştırıp dene." : _parts[i].Name + " takıldı.");
            }));
        }

        private void OnPowerOn()
        {
            if (_busy) return;
            if (NextToInstall() >= 0)
            {
                SetMessage("Önce bütün parçaları geri tak.");
                return;
            }
            for (int i = 0; i < _parts.Count; i++)
            {
                if (!_parts[i].Faulty) continue;
                Mistake("Çalışmadı! İçeride hâlâ arızalı bir parça var.");
                return;
            }
            StartCoroutine(Work(0.8f, "Çalıştırılıyor ...", () =>
            {
                ProductInstance product = _product;
                bool usedFake = false;
                for (int k = 0; k < _parts.Count; k++) if (_parts[k].FakeReplacement) usedFake = true;
                product.SetCondition(ProductCondition.Tamirli);
                if (usedFake) product.MarkFakeParts();
                DayStats.Record(DayStats.Kind.TamirEdildi);
                string summary = product.Data.DisplayName + " tamir edildi!  Harcanan: " + MoneyFormat.Format(_spent) +
                                 "   Hata: " + _mistakes;
                End();
                Debug.Log("[Tamir] " + summary);
            }));
        }

        private void Mistake(string text)
        {
            _mistakes++;
            SetMessage("<color=#ff8a65>" + text + "</color>");
        }

        private IEnumerator Work(float seconds, string progress, System.Action done)
        {
            _busy = true;
            SetMessage(progress);
            Redraw();
            yield return new WaitForSeconds(seconds);
            _busy = false;
            if (!IsOpen) yield break; // Bu sırada Esc'e basıldıysa.
            done();
            if (IsOpen) Redraw();
        }

        private void SetMessage(string text)
        {
            if (_message != null) _message.text = text;
        }

        // ---------------- Arayüz ----------------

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
            _panel = new GameObject("TamirPaneli", typeof(RectTransform));
            _panel.transform.SetParent(transform, false);
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(640f, -170f);
            rt.anchoredPosition = new Vector2(-30f, -45f); // Üstteki para/şüphe göstergesinin altında başlasın.
            var bg = _panel.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.07f, 0.09f, 0.92f);

            _title = MakeText(_panel.transform, 28, FontStyle.Bold, TextAnchor.UpperLeft);
            Anchor(_title.rectTransform, 0f, 1f, 1f, 1f, 24f, -64f, -24f, -18f);

            _steps = MakeText(_panel.transform, 18, FontStyle.Normal, TextAnchor.UpperLeft);
            _steps.color = new Color(0.75f, 0.8f, 0.85f);
            _steps.text = "1) Test et → arızalıyı bul   2) Dıştan içe sök   3) Değiştir\n4) Ters sırayla geri tak   5) Çalıştır          [Esc] Vazgeç";
            Anchor(_steps.rectTransform, 0f, 1f, 1f, 1f, 24f, -120f, -24f, -66f);

            var listGo = new GameObject("Parcalar", typeof(RectTransform));
            listGo.transform.SetParent(_panel.transform, false);
            _list = (RectTransform)listGo.transform;
            Anchor(_list, 0f, 0f, 1f, 1f, 24f, 265f, -24f, -130f);
            var layout = listGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            // Parça açıklaması: parça adına tıklayınca ya da test/sök/tak sırasında o parçayı anlatır.
            _partInfo = MakeText(_panel.transform, 17, FontStyle.Normal, TextAnchor.UpperLeft);
            _partInfo.color = new Color(0.72f, 0.82f, 0.9f);
            Anchor(_partInfo.rectTransform, 0f, 0f, 1f, 0f, 24f, 150f, -24f, 260f);

            _message = MakeText(_panel.transform, 22, FontStyle.Normal, TextAnchor.UpperLeft);
            _message.color = new Color(1f, 0.85f, 0.45f);
            Anchor(_message.rectTransform, 0f, 0f, 1f, 0f, 24f, 80f, -24f, 145f);

            Button power = MakeButton(_panel.transform, "ÇALIŞTIR", new Color(0.2f, 0.55f, 0.3f), OnPowerOn);
            Anchor((RectTransform)power.transform, 0f, 0f, 0.5f, 0f, 24f, 20f, -8f, 70f);
            Button quit = MakeButton(_panel.transform, "Vazgeç (Esc)", new Color(0.35f, 0.25f, 0.25f), Cancel);
            Anchor((RectTransform)quit.transform, 0.5f, 0f, 1f, 0f, 8f, 20f, -24f, 70f);
        }

        private void Redraw()
        {
            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
            DrawPartInfo();

            int outer = OutermostInstalled();
            for (int i = 0; i < _parts.Count; i++)
            {
                int index = i;
                PartState p = _parts[i];

                var row = new GameObject("Satir_" + p.Name, typeof(RectTransform));
                row.transform.SetParent(_list, false);
                var h = row.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 8f;
                h.childControlWidth = true;
                h.childControlHeight = true;
                h.childForceExpandWidth = false;
                var rowSize = row.AddComponent<LayoutElement>();
                rowSize.minHeight = 44f;

                Text partLabel = MakeText(row.transform, 22, FontStyle.Bold, TextAnchor.MiddleLeft);
                partLabel.text = (i + 1) + ". " + p.Name + (i == _focus ? "  <color=#90caf9>•</color>" : "");
                partLabel.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;
                MakeClickable(partLabel, () => { _focus = index; Redraw(); });

                Text status = MakeText(row.transform, 20, FontStyle.Normal, TextAnchor.MiddleLeft);
                status.text = StatusText(p);
                status.gameObject.AddComponent<LayoutElement>().preferredWidth = 170f;

                bool interactable = !_busy;
                if (!p.Tested) AddRowButton(row.transform, "Test", new Color(0.25f, 0.4f, 0.6f), () => OnTest(index), interactable);
                if (!p.Removed) AddRowButton(row.transform, "Sök", new Color(0.45f, 0.35f, 0.2f), () => OnRemove(index), interactable && i == outer);
                if (p.Removed && p.Faulty)
                {
                    int original = PartStock.Count(_product.Data, p.Name, false);
                    int fakeCount = PartStock.Count(_product.Data, p.Name, true);
                    if (original > 0) AddRowButton(row.transform, "Stoktan (" + original + ")", new Color(0.2f, 0.45f, 0.55f), () => OnUseStock(index, false), interactable);
                    if (fakeCount > 0) AddRowButton(row.transform, "Sahte parça (" + fakeCount + ")", new Color(0.55f, 0.3f, 0.45f), () => OnUseStock(index, true), interactable);
                    AddRowButton(row.transform, "Satın al " + MoneyFormat.Format(p.Cost), new Color(0.6f, 0.35f, 0.15f), () => OnReplace(index), interactable);
                }
                if (p.Removed && !p.Faulty) AddRowButton(row.transform, "Tak", new Color(0.2f, 0.5f, 0.35f), () => OnInstall(index), interactable);
            }
        }

        private void DrawPartInfo()
        {
            if (_partInfo == null) return;
            if (_focus < 0 || _focus >= _parts.Count)
            {
                _partInfo.text = "<i>Parça adına tıkla: ne işe yaradığını ve bozulunca ne olduğunu gör.</i>";
                return;
            }
            PartState p = _parts[_focus];
            string text = "<b>" + p.Name + ":</b> " + PartGuide.Describe(p.Name);
            if (p.Removed && p.Faulty) text += "\n<color=#ffcc80>" + PartGuide.ReplaceOptions + "</color>";
            _partInfo.text = text;
        }

        // Yazıyı tıklanabilir yapar (arka plansız buton).
        private static void MakeClickable(Text text, UnityEngine.Events.UnityAction onClick)
        {
            text.raycastTarget = true;
            var button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            button.onClick.AddListener(onClick);
        }

        private static string StatusText(PartState p)
        {
            string place = p.Removed ? "<color=#90a4ae>sökülü</color>" : "takılı";
            string test = p.Replaced ? (p.FakeReplacement ? "  <color=#ce93d8>SAHTE PARÇA</color>" : "  <color=#81c784>YENİ</color>")
                : !p.Tested ? "  <color=#90a4ae>?</color>"
                : p.Faulty ? "  <color=#ff6e40>ARIZALI</color>" : "  <color=#81c784>sağlam</color>";
            return place + test;
        }

        private void AddRowButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick, bool interactable)
        {
            Button b = MakeButton(parent, label, color, onClick);
            b.interactable = interactable;
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = label.Length > 6 ? 170f : 80f;
        }

        private Button MakeButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Buton_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            Text text = MakeText(go.transform, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
            text.text = label;
            Anchor(text.rectTransform, 0f, 0f, 1f, 1f, 4f, 2f, -4f, -2f);
            return button;
        }

        private Text MakeText(Transform parent, int size, FontStyle style, TextAnchor anchor)
        {
            var go = new GameObject("Yazi", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = Color.white;
            text.supportRichText = true;
            text.raycastTarget = false;
            return text;
        }

        private static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY,
            float left, float bottom, float right, float top)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }
    }
}
