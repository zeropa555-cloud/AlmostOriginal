// ============================================================================
// Almost Original: Fake & Flip Simulator · DismantleMinigame.cs
// Mekanik: Söküm mini oyunu: hurda ya da sahte ürünü dıştan içe parçalarına ayır; her parçada kayan
//          iğneyi yeşilde durdur, ıskalarsan parça kırılır.
// Neden:   Hurdadan parça kazanmayı beceri gerektiren bir ana dönüştürmek için.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Day;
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
    /// Söküm mini oyunu (mini oyun 3, prototip). Hurda ya da sahte ürünü parçalarına ayırırız:
    /// parçalar dıştan içe sırayla sökülür; her parçada kayan iğneyi yeşil bölgede durdurmak gerekir.
    /// Iskalarsan parça kırılır, stoğa girmez. Hurdada bazı parçalar zaten ölüdür (sökünce anlaşılır).
    /// Sahte üründen çıkan parçalar "sahte parça" olarak stoğa girer. Bitince ürün yok olur.
    /// Arayüz kodla kurulur; sadece tıklayınca yeniden çizilir. İğne Update'te O(1) hareket eder.
    /// </summary>
    public sealed class DismantleMinigame : MonoBehaviour
    {
        [Tooltip("Hurdada bir parçanın zaten ölü olma olasılığı.")]
        [Range(0f, 1f)] [SerializeField] private float junkDeadPartChance = 0.5f;
        [SerializeField] private float zoneWidth = 0.22f;
        [Tooltip("İğnenin saniyedeki tur sayısı.")]
        [SerializeField] private float needleSpeed = 0.8f;

        private enum PartResult { Takili, Stokta, Kirildi, Olu }

        private ProductInstance _product;
        private bool _fakeParts;
        private readonly List<PartResult> _results = new List<PartResult>(8);
        private readonly List<bool> _dead = new List<bool>(8);
        private readonly List<bool> _partFake = new List<bool>(8);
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
            var player = FindAnyObjectByType<FirstPersonController>();
            var interactor = FindAnyObjectByType<Interactor>();
            _session = new WorkbenchSession(player, interactor, 0.55f, 0.35f, 0.35f);
            if (!_session.IsValid)
            {
                Debug.LogError("[DismantleMinigame] Oyuncu ya da kamera bulunamadı; söküm kapalı.", this);
                enabled = false;
                return;
            }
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
            var action = product.GetComponent<DismantleAction>();
            if (action == null) action = product.gameObject.AddComponent<DismantleAction>();
            action.Init(this);
        }

        // ---------------- Açma / kapama ----------------

        public void Begin(ProductInstance product)
        {
            if (IsOpen || product == null || product.Data == null || product.Data.Parts.Length == 0) return;
            _product = product;
            _fakeParts = product.Condition == ProductCondition.Sahte;
            bool junk = product.Condition == ProductCondition.Hurda;
            // Ölü parça olasılığı: hurdada yüksek, bozukta hasara göre, sağlam/tamirli/sahtede yok.
            float deadChance = junk ? junkDeadPartChance
                : product.Condition == ProductCondition.Bozuk ? product.Damage * 0.5f : 0f;
            int count = product.Data.Parts.Length;
            _results.Clear();
            _dead.Clear();
            _partFake.Clear();
            for (int i = 0; i < count; i++)
            {
                _results.Add(PartResult.Takili);
                _dead.Add(Random.value < deadChance);
                _partFake.Add(false);
            }
            if (_fakeParts) AssignFakeParts(product, count);
            // En az bir parça kurtarılabilir olsun, yoksa sökmenin anlamı kalmaz.
            if (!_dead.Contains(false)) _dead[Random.Range(0, count)] = false;

            _aligning = -1;
            IsOpen = true;
            _session.Enter(product.transform);
            _panel.SetActive(true);
            _barRoot.SetActive(false);
            _message.text = "En dıştaki parçadan başla.";
            Redraw();
        }

        // Sahte ürünün parçaları orijinallik oranına göre: "%25 sahte · %75 orijinal" → 5 parçanın ~4'ü orijinal.
        // Bizim çakmada oran = iyi malzemeli detaylar; başkasının sahtesinde oran = orijinale benzerlik.
        private void AssignFakeParts(ProductInstance product, int count)
        {
            float originalRatio = product.MadeByPlayer ? product.OriginalPartRatio : product.FakeQuality;
            int fakeCount = Mathf.Clamp(count - Mathf.RoundToInt(count * originalRatio), 1, count); // Sahte üründe en az 1 sahte parça.
            for (int placed = 0, guard = 0; placed < fakeCount && guard < 100; guard++)
            {
                int i = Random.Range(0, count);
                if (_partFake[i]) continue;
                _partFake[i] = true;
                placed++;
            }
        }

        private void End()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _aligning = -1;
            _product = null;
            _panel.SetActive(false);
            _session.Exit();
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                // Yarıda bırakılırsa: sökülen parçalar stokta kalır, ürün yine de parçalanmış sayılır.
                if (AnyRemoved()) FinishProduct();
                End();
                return;
            }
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

        private int OutermostInstalled()
        {
            for (int i = 0; i < _results.Count; i++) if (_results[i] == PartResult.Takili) return i;
            return -1;
        }

        private bool AnyRemoved()
        {
            for (int i = 0; i < _results.Count; i++) if (_results[i] != PartResult.Takili) return true;
            return false;
        }

        private void StartRemove(int index)
        {
            if (_aligning >= 0 || index != OutermostInstalled()) return;
            _aligning = index;
            float center = Random.Range(zoneWidth * 0.5f + 0.05f, 0.95f - zoneWidth * 0.5f);
            _zoneMin = center - zoneWidth * 0.5f;
            _zoneMax = center + zoneWidth * 0.5f;
            _zone.anchorMin = new Vector2(_zoneMin, 0f);
            _zone.anchorMax = new Vector2(_zoneMax, 1f);
            _barRoot.SetActive(true);
            _message.text = "Sök: " + PartName(index) + " — iğne yeşildeyken DURDUR'a bas (ya da Boşluk).\n" + PartInfoLine(index);
            Redraw();
        }

        private void StopNeedle()
        {
            if (_aligning < 0) return;
            int i = _aligning;
            _aligning = -1;
            _barRoot.SetActive(false);
            bool hit = _needle >= _zoneMin && _needle <= _zoneMax;
            string name = PartName(i);

            if (!hit)
            {
                _results[i] = PartResult.Kirildi;
                _message.text = "<color=#ff8a65>" + name + " kırıldı! Acele ettin.</color>";
            }
            else if (_dead[i])
            {
                _results[i] = PartResult.Olu;
                _message.text = "<color=#ffd54f>" + name + " temiz söküldü ama zaten ölü, işe yaramaz.</color>";
            }
            else
            {
                _results[i] = PartResult.Stokta;
                PartStock.Add(_product.Data, name, _partFake[i]);
                _message.text = "<color=#66bb6a>" + name + (_partFake[i] ? " (sahte parça)" : "") + " stoğa girdi.</color>";
            }

            if (OutermostInstalled() < 0)
            {
                int saved = 0;
                for (int k = 0; k < _results.Count; k++) if (_results[k] == PartResult.Stokta) saved++;
                _message.text += "\nBitti: " + saved + "/" + _results.Count + " parça stokta. (Esc ile çık)";
                Debug.Log($"[Söküm] {_product.DisplayName}: {saved}/{_results.Count} parça stoğa girdi" + (_fakeParts ? " (sahte)" : ""));
                FinishProduct();
            }
            Redraw();
        }

        // Ürün sahneden kalkar: artık parçalarına ayrıldı.
        private void FinishProduct()
        {
            if (_product == null) return;
            DayStats.Record(DayStats.Kind.Sokuldu);
            Destroy(_product.gameObject); // Kamera hedefi Enter'da sabitlendi; ürünün gitmesi onu bozmaz.
        }

        private string PartName(int i) => _product.Data.Parts[i].name;

        // Parçanın kısa açıklaması (PartGuide), mesaj alanında küçük ve soluk.
        private string PartInfoLine(int i) => "<size=15><color=#b0c4d4>" + PartName(i) + ": " + PartGuide.Describe(PartName(i)) + "</color></size>";

        private void ShowPartInfo(int i)
        {
            if (_aligning >= 0) return; // Zamanlama sırasında mesajı bozmayalım.
            _message.text = PartInfoLine(i);
        }

        // ---------------- Arayüz ----------------

        private void Redraw()
        {
            ProtoUi.Clear(_content);
            if (_product == null) return;
            _title.text = "SÖKÜM: " + _product.DisplayName + "  (" + _product.ConditionLabel() + ")";
            _info.text = "Parçaları dıştan içe sırayla sök (parça adına tıkla: ne işe yarar). Iskalarsan parça kırılır. " +
                         (_fakeParts ? "Sahte üründe parçaların bir kısmı sahte (orijinallik oranı kadar orijinal). Sahte parça tamirde ürünü 'sahte parçalı' yapar."
                                     : "Orijinal parçalar stoğa girer. Hurda ve bozuk üründe bazı parçalar zaten ölüdür.");

            int outer = OutermostInstalled();
            for (int i = 0; i < _results.Count; i++)
            {
                var row = Row(42f);
                Text label = ProtoUi.Label(row, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
                label.text = (i + 1) + ". " + PartName(i);
                label.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;
                int infoIndex = i;
                label.raycastTarget = true;
                var labelButton = label.gameObject.AddComponent<Button>();
                labelButton.targetGraphic = label;
                labelButton.onClick.AddListener(() => ShowPartInfo(infoIndex));

                if (_results[i] == PartResult.Takili)
                {
                    int index = i;
                    Button b = ProtoUi.Button(row, "Sök", new Color(0.45f, 0.35f, 0.2f), () => StartRemove(index));
                    b.interactable = i == outer && _aligning < 0;
                    b.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;
                    continue;
                }
                Text result = ProtoUi.Label(row, 20, FontStyle.Normal, TextAnchor.MiddleLeft);
                switch (_results[i])
                {
                    case PartResult.Stokta: result.text = _partFake[i] ? "<color=#ce93d8>stokta (sahte)</color>" : "<color=#66bb6a>stokta</color>"; break;
                    case PartResult.Kirildi: result.text = "<color=#ff8a65>kırıldı</color>"; break;
                    default: result.text = "<color=#ffd54f>ölü parça</color>"; break;
                }
                result.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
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
            _panel = ProtoUi.Panel(transform, "SokumPaneli", new Color(0.06f, 0.07f, 0.09f, 0.92f));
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

            // Zamanlama çubuğu: gri zemin, yeşil bölge, beyaz iğne + DURDUR.
            _barRoot = new GameObject("Zamanlama", typeof(RectTransform));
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

            Button quit = ProtoUi.Button(_panel.transform, "Kapat (Esc)", new Color(0.35f, 0.25f, 0.25f), () =>
            {
                if (AnyRemoved() && _product != null) FinishProduct();
                End();
            });
            ProtoUi.Anchor((RectTransform)quit.transform, 0.6f, 0f, 1f, 0f, 0f, 16f, -22f, 60f);
        }
    }
}
