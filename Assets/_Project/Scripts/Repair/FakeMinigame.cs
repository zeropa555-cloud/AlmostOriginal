// ============================================================================
// Almost Original: Fake & Flip Simulator · FakeMinigame.cs
// Mekanik: Çakma üretim mini oyunu: hangi orijinalin çakması, isim (ör. 'Kaysı Fon 18 Pro'), ele
//          veren 3 detay için malzeme ve hizalama.
// Neden:   Oyunun ana fikri: orijinale ne kadar benzerse o kadar değerli ama o kadar riskli bir
//          'neredeyse orijinal' ürün yapmak.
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
    /// Çakma üretim mini oyunu (prototip, gri kutu arayüz). Sıfırdan, orijinale benzeyen ama farklı isimli ürün yaparız:
    /// 1) Ürün seç (hangi orijinalin çakması).  2) İsim seç (3 öneri: "Kaysı Fon 18 Pro" gibi).
    /// 3) Ele veren 3 detayın her biri için malzeme seç (ucuz/orta/iyi) ve hizala (kayan iğneyi yeşilde durdur).
    /// 4) Benzerlik % çıkar; öde, yeni çakma ürün tezgâhta belirir.
    /// Benzerlik: satış değerini belirler; ileride şüpheyi de etkileyecek.
    /// Arayüz kodla kurulur; sadece tıklayınca yeniden çizilir. İğne Update'te O(1) hareket eder.
    /// </summary>
    public sealed class FakeMinigame : MonoBehaviour
    {
        [Tooltip("Çakması yapılabilecek ürünler (sahne kurucu doldurur).")]
        [SerializeField] private ProductData[] catalog;

        [Header("Malzeme: ucuz / orta / iyi")]
        [SerializeField] private float[] materialCostRatio = { 0.1f, 0.25f, 0.5f };
        [SerializeField] private float[] materialScore = { 0.5f, 0.75f, 1f };
        [SerializeField] private float[] zoneWidth = { 0.12f, 0.2f, 0.3f };
        [Tooltip("Hizalamada ıskalanırsa puanın bu kadarı kalır.")]
        [SerializeField] private float missMultiplier = 0.6f;
        [Tooltip("İğnenin saniyedeki tur sayısı.")]
        [SerializeField] private float needleSpeed = 0.9f;

        private static readonly string[] MaterialNames = { "Ucuz", "Orta", "İyi" };

        private enum Step { ChooseProduct, ChooseName, Details, Ready }

        private Step _step;
        private FakeProductionStation _station;
        private ProductData _product;
        private string _knockoffName;
        private readonly List<string> _nameOptions = new List<string>(3);
        private string _nameDraft = "";
        private const int NameMinLength = 2;
        private const int NameMaxLength = 28;
        private int[] _material = new int[3];
        private float[] _score = new float[3];
        private int _aligning = -1;
        private float _needle;
        private float _zoneMin, _zoneMax;

        private WorkbenchSession _session;
        private Wallet _wallet;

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
            _wallet = FindAnyObjectByType<Wallet>();
            _session = new WorkbenchSession(player, interactor, 0.75f, 0.6f, 0.35f);
            if (!_session.IsValid)
            {
                Debug.LogError("[FakeMinigame] Oyuncu ya da kamera bulunamadı; çakma üretim kapalı.", this);
                enabled = false;
                return;
            }
            EnsureUiInput();
            BuildUi();
            _panel.SetActive(false);
        }

        // ---------------- Açma / kapama ----------------

        public void Begin(FakeProductionStation station)
        {
            if (IsOpen || station == null) return;
            _station = station;
            IsOpen = true;
            _session.Enter(station.SpawnPoint);
            _panel.SetActive(true);
            GoTo(Step.ChooseProduct);
        }

        private void End()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _aligning = -1;
            _panel.SetActive(false);
            _session.Exit();
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { End(); return; }

            if (_aligning >= 0)
            {
                _needle = Mathf.PingPong(Time.time * needleSpeed * 2f, 1f);
                _needleRt.anchorMin = new Vector2(_needle, 0f);
                _needleRt.anchorMax = new Vector2(_needle, 1f);
                if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) StopNeedle();
            }
        }

        private void LateUpdate()
        {
            if (IsOpen) _session.Tick(Time.deltaTime);
        }

        // ---------------- Adımlar ----------------

        private void GoTo(Step step)
        {
            _step = step;
            _aligning = -1;
            _barRoot.SetActive(false);
            Redraw();
        }

        private void PickProduct(ProductData data)
        {
            _product = data;
            _nameOptions.Clear();
            _nameDraft = "";
            KnockoffNames.Generate(data.DisplayName, _nameOptions);
            GoTo(Step.ChooseName);
        }

        // Oyuncunun kendi yazdığı isim. Orijinal adın aynısı olamaz: o zaman çakma değil sahte olur.
        private void PickCustomName()
        {
            string trimmed = _nameDraft.Trim();
            if (trimmed.Length < NameMinLength)
            {
                SetMessage("<color=#ff8a65>İsim en az " + NameMinLength + " harf olmalı.</color>");
                return;
            }
            if (string.Equals(trimmed, _product.DisplayName, System.StringComparison.CurrentCultureIgnoreCase))
            {
                SetMessage("<color=#ff8a65>Orijinalin adının aynısı olmaz; o zaman çakma değil sahte olur. Biraz değiştir.</color>");
                return;
            }
            PickName(trimmed);
        }

        private void PickName(string knockoff)
        {
            _knockoffName = knockoff;
            for (int i = 0; i < 3; i++) { _material[i] = -1; _score[i] = -1f; }
            GoTo(Step.Details);
        }

        private void PickMaterial(int detail, int material)
        {
            if (_aligning >= 0) return;
            _material[detail] = material;
            _aligning = detail;
            float width = zoneWidth[material];
            float center = Random.Range(width * 0.5f + 0.05f, 0.95f - width * 0.5f);
            _zoneMin = center - width * 0.5f;
            _zoneMax = center + width * 0.5f;
            _zone.anchorMin = new Vector2(_zoneMin, 0f);
            _zone.anchorMax = new Vector2(_zoneMax, 1f);
            _barRoot.SetActive(true);
            SetMessage("Hizala: " + Tell(detail) + " — iğne yeşildeyken DURDUR'a bas (ya da Boşluk).");
            Redraw();
        }

        private void StopNeedle()
        {
            if (_aligning < 0) return;
            int d = _aligning;
            bool hit = _needle >= _zoneMin && _needle <= _zoneMax;
            _score[d] = materialScore[_material[d]] * (hit ? 1f : missMultiplier);
            _aligning = -1;
            _barRoot.SetActive(false);
            SetMessage(hit ? Tell(d) + ": tam isabet!" : "<color=#ff8a65>" + Tell(d) + ": kaydı, biraz özensiz oldu.</color>");
            bool allDone = true;
            for (int i = 0; i < 3; i++) if (_score[i] < 0f) allDone = false;
            if (allDone) GoTo(Step.Ready);
            else Redraw();
        }

        private void Produce()
        {
            int total = TotalCost();
            if (_wallet == null || !_wallet.TrySpend(total))
            {
                SetMessage("<color=#ff8a65>Paran yetmiyor: " + MoneyFormat.Format(total) + "</color>");
                return;
            }
            float similarity = Similarity();
            Transform spawn = _station.SpawnPoint;
            GameObject item = Instantiate(_product.Prefab, spawn.position + Vector3.up * 0.05f, spawn.rotation);
            var instance = item.GetComponent<ProductInstance>();
            DayStats.Record(DayStats.Kind.CakmaUretildi);
            if (instance != null) instance.MakeKnockoff(_knockoffName, similarity, OriginalPartRatio());
            item.name = _knockoffName + " (çakma)";
            Debug.Log($"[Çakma] {_knockoffName} üretildi. Benzerlik %{Mathf.RoundToInt(similarity * 100f)}, maliyet {MoneyFormat.Format(total)}");
            End();
        }

        // "İyi" malzemeyle yapılan detay orijinal parça sayılır.
        private float OriginalPartRatio()
        {
            int original = 0;
            for (int i = 0; i < 3; i++) if (_material[i] == 2) original++;
            return original / 3f;
        }

        private float Similarity()
        {
            float sum = 0f;
            for (int i = 0; i < 3; i++) sum += Mathf.Max(0f, _score[i]);
            return sum / 3f;
        }

        private int MaterialCost(int material) =>
            Mathf.Max(10, Mathf.RoundToInt(_product.FakeCost * materialCostRatio[material] / 10f) * 10);

        private int TotalCost()
        {
            int total = _product.FakeCost;
            for (int i = 0; i < 3; i++) if (_material[i] >= 0) total += MaterialCost(_material[i]);
            return total;
        }

        private string Tell(int i)
        {
            string[] tells = _product.FakeTells;
            return tells != null && i < tells.Length ? tells[i] : "Detay " + (i + 1);
        }

        private void SetMessage(string text) => _message.text = text;

        // ---------------- Arayüz ----------------

        private void Redraw()
        {
            ProtoUi.Clear(_content);
            switch (_step)
            {
                case Step.ChooseProduct:
                    _title.text = "ÇAKMA ÜRET: hangi ürünün çakması?";
                    _info.text = "Orijinale benzeyen ama farklı isimli kendi ürünümüzü yapıyoruz. Parça seti fiyatı ve tahmini satış:";
                    SetMessage("Bir ürün seç.");
                    if (catalog == null) break;
                    foreach (ProductData data in catalog)
                    {
                        if (data == null || !data.CanBeFaked || data.Prefab == null) continue;
                        ProductData captured = data;
                        string label = data.DisplayName + "   ·   set " + MoneyFormat.Format(data.FakeCost) +
                                       "   ·   satış " + MoneyFormat.Format(data.SellFake.min) + "-" + MoneyFormat.Format(data.SellFake.max);
                        AddWideButton(label, new Color(0.25f, 0.3f, 0.4f), () => PickProduct(captured));
                    }
                    break;

                case Step.ChooseName:
                    _title.text = "ÇAKMA ÜRET: " + _product.DisplayName;
                    _info.text = "Çakmanın adını seç ya da kendin yaz. Orijinale ne kadar benzerse müşteri o kadar kolay kanar.";
                    SetMessage("Bir öneri seç ya da aşağıya kendi ismini yaz.");
                    foreach (string option in _nameOptions)
                    {
                        string captured = option;
                        AddWideButton(option, new Color(0.35f, 0.3f, 0.45f), () => PickName(captured));
                    }
                    AddCustomNameRow();
                    break;

                case Step.Details:
                case Step.Ready:
                    _title.text = "ÇAKMA: " + _knockoffName + "  (" + _product.DisplayName + " benzeri)";
                    _info.text = "Ucuz parça seti " + MoneyFormat.Format(_product.FakeCost) +
                                 ". Ele veren her detay için malzeme seç, sonra hizala.\nToplam: " + MoneyFormat.Format(TotalCost());
                    for (int i = 0; i < 3; i++) AddDetailRow(i);
                    if (_step == Step.Ready)
                    {
                        int pct = Mathf.RoundToInt(Similarity() * 100f);
                        SetMessage("Benzerlik: %" + pct + "   ·   Tahmini satış ~" +
                                   MoneyFormat.Format(Mathf.RoundToInt(Mathf.Lerp(_product.SellFake.min, _product.SellFake.max, Similarity()))));
                        AddWideButton("ÜRET  (öde " + MoneyFormat.Format(TotalCost()) + ")", new Color(0.2f, 0.55f, 0.3f), Produce);
                    }
                    break;
            }
        }

        private void AddDetailRow(int i)
        {
            var row = Row(46f);
            Text label = ProtoUi.Label(row, 21, FontStyle.Bold, TextAnchor.MiddleLeft);
            label.text = (i + 1) + ". " + Tell(i);
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 230f;

            if (_score[i] >= 0f)
            {
                Text result = ProtoUi.Label(row, 20, FontStyle.Normal, TextAnchor.MiddleLeft);
                result.text = MaterialNames[_material[i]] + " malzeme  ·  puan %" + Mathf.RoundToInt(_score[i] * 100f);
                result.gameObject.AddComponent<LayoutElement>().preferredWidth = 330f;
                return;
            }
            for (int m = 0; m < 3; m++)
            {
                int detail = i, material = m;
                Button b = ProtoUi.Button(row, MaterialNames[m] + " " + MoneyFormat.Format(MaterialCost(m)),
                    new Color(0.3f + 0.1f * m, 0.35f, 0.25f), () => PickMaterial(detail, material));
                b.interactable = _aligning < 0;
                b.gameObject.AddComponent<LayoutElement>().preferredWidth = 110f;
            }
        }

        private void AddCustomNameRow()
        {
            var row = Row(46f);
            InputField input = ProtoUi.Input(row, "Kendi ismin... (ör. " + _product.DisplayName + " benzeri)", NameMaxLength);
            input.text = _nameDraft;
            input.onValueChanged.AddListener(value => _nameDraft = value);
            input.onEndEdit.AddListener(_ =>
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) PickCustomName();
            });
            input.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button use = ProtoUi.Button(row, "Bu adı kullan", new Color(0.2f, 0.45f, 0.55f), PickCustomName);
            use.gameObject.AddComponent<LayoutElement>().preferredWidth = 170f;
        }

        private void AddWideButton(string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            Button b = ProtoUi.Button(_content, label, color, onClick);
            b.gameObject.AddComponent<LayoutElement>().minHeight = 46f;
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
            _panel = ProtoUi.Panel(transform, "CakmaPaneli", new Color(0.06f, 0.07f, 0.09f, 0.92f));
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(760f, -170f);
            rt.anchoredPosition = new Vector2(-30f, -45f); // Üstteki para/şüphe göstergesinin altında başlasın.

            _title = ProtoUi.Label(_panel.transform, 26, FontStyle.Bold, TextAnchor.UpperLeft);
            ProtoUi.Anchor(_title.rectTransform, 0f, 1f, 1f, 1f, 24f, -60f, -24f, -18f);
            _info = ProtoUi.Label(_panel.transform, 18, FontStyle.Normal, TextAnchor.UpperLeft);
            _info.color = new Color(0.75f, 0.8f, 0.85f);
            ProtoUi.Anchor(_info.rectTransform, 0f, 1f, 1f, 1f, 24f, -120f, -24f, -62f);

            var content = new GameObject("Icerik", typeof(RectTransform));
            content.transform.SetParent(_panel.transform, false);
            _content = (RectTransform)content.transform;
            ProtoUi.Anchor(_content, 0f, 0f, 1f, 1f, 24f, 210f, -24f, -128f);
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;

            // Hizalama çubuğu: gri zemin, yeşil bölge, beyaz iğne + DURDUR.
            _barRoot = new GameObject("Hizalama", typeof(RectTransform));
            _barRoot.transform.SetParent(_panel.transform, false);
            ProtoUi.Anchor((RectTransform)_barRoot.transform, 0f, 0f, 1f, 0f, 24f, 140f, -24f, 200f);
            GameObject bar = ProtoUi.Panel(_barRoot.transform, "Cubuk", new Color(0.25f, 0.25f, 0.28f));
            ProtoUi.Anchor((RectTransform)bar.transform, 0f, 0f, 0.72f, 1f, 0f, 0f, 0f, 0f);
            GameObject zone = ProtoUi.Panel(bar.transform, "YesilBolge", new Color(0.3f, 0.75f, 0.4f));
            _zone = (RectTransform)zone.transform;
            _zone.offsetMin = _zone.offsetMax = Vector2.zero;
            GameObject needle = ProtoUi.Panel(bar.transform, "Igne", Color.white);
            _needleRt = (RectTransform)needle.transform;
            _needleRt.sizeDelta = new Vector2(6f, 0f);
            _needleRt.offsetMin = new Vector2(-3f, 0f);
            _needleRt.offsetMax = new Vector2(3f, 0f);
            Button stop = ProtoUi.Button(_barRoot.transform, "DURDUR", new Color(0.65f, 0.35f, 0.15f), StopNeedle);
            ProtoUi.Anchor((RectTransform)stop.transform, 0.75f, 0f, 1f, 1f, 0f, 0f, 0f, 0f);

            _message = ProtoUi.Label(_panel.transform, 21, FontStyle.Normal, TextAnchor.UpperLeft);
            _message.color = new Color(1f, 0.85f, 0.45f);
            ProtoUi.Anchor(_message.rectTransform, 0f, 0f, 1f, 0f, 24f, 75f, -24f, 135f);

            Button quit = ProtoUi.Button(_panel.transform, "Vazgeç (Esc)", new Color(0.35f, 0.25f, 0.25f), End);
            ProtoUi.Anchor((RectTransform)quit.transform, 0.6f, 0f, 1f, 0f, 0f, 18f, -24f, 64f);
        }
    }

    /// <summary>Orijinal isimden 3 çakma isim önerisi üretir (harf düşürme, harf değiştirme, ek).</summary>
    public static class KnockoffNames
    {
        public static void Generate(string original, List<string> results)
        {
            results.Clear();
            string[] words = original.Split(' ');
            string first = words[0];
            string rest = words.Length > 1 ? original.Substring(first.Length) : "";

            // 1) İlk kelimeden bir sesli harf düşür: "Kayısı" -> "Kaysı"
            string dropped = DropVowel(first);
            Add(results, dropped + rest, original);
            // 2) İki komşu harfin yerini değiştir: "Kayısı" -> "Kaıysı"
            if (first.Length > 3) Add(results, first.Substring(0, 2) + first[3] + first[2] + first.Substring(4) + rest, original);
            // 3) Sonuna ek: "Kayısı Fon 18 Pro" -> "Kayısı Fon 18 Pro Max+"
            Add(results, original + (original.EndsWith("Pro") ? " Max+" : " Plus"), original);
            // Yedek: çift harf
            if (results.Count < 3) Add(results, first + first[first.Length - 1] + rest, original);
        }

        private static string DropVowel(string word)
        {
            const string vowels = "aeıioöuüAEIİOÖUÜ";
            for (int i = word.Length - 2; i > 0; i--)
            {
                if (vowels.IndexOf(word[i]) >= 0) return word.Remove(i, 1);
            }
            return word + "o";
        }

        private static void Add(List<string> results, string candidate, string original)
        {
            if (candidate != original && !results.Contains(candidate) && results.Count < 3) results.Add(candidate);
        }
    }
}
