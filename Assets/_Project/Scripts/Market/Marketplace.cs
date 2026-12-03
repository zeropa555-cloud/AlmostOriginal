// ============================================================================
// Almost Original: Fake & Flip Simulator · Marketplace.cs
// Mekanik: Online ilan ve pazarlık: ürünü fiyatıyla ilana koy, alıcı teklif atar; kabul / karşı
//          teklif / reddet. Farklı alıcı tipleri.
// Neden:   Ürünü satmanın bir yolu olarak pazarlık kararı eklemek; alıcı tipleri her teklifi farklı
//          kılar.
// ============================================================================

using System.Collections.Generic;
using System.Text;
using AlmostOriginal.Day;
using AlmostOriginal.Economy;
using AlmostOriginal.Inventory;
using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Market
{
    /// <summary>
    /// Online ilan ve pazarlık v0 (prototip, gri kutu arayüz). Atölyedeki bilgisayardan açılır.
    /// Akış: ürünü fiyatıyla ilana koy → bir süre sonra alıcı mesaj atar (teklif) → kabul et / karşı teklif / reddet.
    /// Alıcı tipleri: normal (%65, değerin %85-97'si civarı teklif), ölü fiyatçı (%20, %50-65 teklif, az sabır), cömert (%15).
    /// Alıcının içinden geçen en yüksek fiyat gizlidir; sabrı 1-3 tur.
    /// Satılınca para cüzdana girer, ürün atölyeden kalkar (kargoya verildi).
    /// Zaman bilgisayar kapalıyken de akar; yeni teklif gelince ekranda kısa bir bildirim çıkar.
    /// Kare başına iş: ilan sayısı kadar zaman kontrolü (en fazla 3). Arayüz sadece değişince yeniden çizilir.
    /// Satış şüphe/ün sistemine bildirilir (Reputation): sahte satmak şüpheyi artırır, dürüst satış ünü.
    /// </summary>
    public sealed class Marketplace : MonoBehaviour
    {
        [SerializeField] private int maxListings = 3;
        [Tooltip("İlana koyduktan / alıcı gittikten sonra yeni mesajın gelme süresi (saniye, prototip için kısa).")]
        [SerializeField] private Vector2 messageDelaySec = new Vector2(8f, 20f);
        [Range(0f, 1f)] [SerializeField] private float lowballChance = 0.2f;
        [Range(0f, 1f)] [SerializeField] private float generousChance = 0.15f;
        [SerializeField] private int priceStep = 50;
        [SerializeField] private float toastSeconds = 4f;

        private static readonly string[] BuyerNames = { "Kerem_34", "ayse.k", "Mert T.", "Selin", "hızlıalıcı", "Burak_06", "Zeynep", "Ozan A." };

        private sealed class Listing
        {
            public ProductInstance Product;
            public string Name;
            public int Asking;
            public float NextMessageAt;
            // Alıcı (yoksa BuyerName null)
            public string BuyerName;
            public int BuyerMax;
            public int Offer;
            public int Patience;
            public bool OfferPending;
            public readonly List<string> Log = new List<string>(8);
        }

        private readonly List<Listing> _listings = new List<Listing>(4);
        private readonly List<ProductInstance> _candidates = new List<ProductInstance>(32);
        private readonly StringBuilder _sb = new StringBuilder(256);

        private Wallet _wallet;
        private Reputation _reputation;
        private WorkbenchSession _session;
        private Listing _selected;
        private ProductInstance _draftProduct;
        private int _draftPrice;
        private int _counterPrice;

        private GameObject _panel;
        private Text _message;
        private RectTransform _left;
        private RectTransform _right;
        private Text _toast;
        private float _toastUntil;

        public bool IsOpen { get; private set; }

        /// <summary>Cevap bekleyen teklif sayısı (bilgisayarın yazısında gösterilir).</summary>
        public int PendingOffers
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _listings.Count; i++) if (_listings[i].OfferPending) n++;
                return n;
            }
        }

        private void Awake()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            _reputation = FindAnyObjectByType<Reputation>();
            var player = FindAnyObjectByType<FirstPersonController>();
            var interactor = FindAnyObjectByType<Interactor>();
            _session = new WorkbenchSession(player, interactor, 0.05f, 0.55f, 0.35f);
            if (!_session.IsValid || _wallet == null)
            {
                Debug.LogError("[Marketplace] Oyuncu, kamera ya da cüzdan bulunamadı; ilanlar kapalı.", this);
                enabled = false;
                return;
            }
            EnsureUiInput();
            BuildUi();
            _panel.SetActive(false);
            _toast.enabled = false;
        }

        // ---------------- Açma / kapama ----------------

        public void Open(Transform screen)
        {
            if (IsOpen) return;
            IsOpen = true;
            _session.Enter(screen);
            _panel.SetActive(true);
            _toast.enabled = false;
            if (_selected == null && _listings.Count > 0) _selected = FirstPendingOrFirst();
            _message.text = "İlana koymak için soldan ürün seç, fiyatı ayarla.";
            Redraw();
        }

        private void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _panel.SetActive(false);
            _session.Exit();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (IsOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();

            float now = Time.time;
            bool changed = false;
            for (int i = _listings.Count - 1; i >= 0; i--)
            {
                Listing l = _listings[i];
                if (l.Product == null) // Ürün atölyeden kalktı (söküldü vb.): ilan düşer.
                {
                    _listings.RemoveAt(i);
                    if (_selected == l) _selected = null;
                    changed = true;
                    continue;
                }
                if (l.BuyerName == null && now >= l.NextMessageAt)
                {
                    NewBuyer(l);
                    changed = true;
                }
            }
            if (changed && IsOpen) Redraw();
            if (_toast.enabled && now >= _toastUntil) _toast.enabled = false;
        }

        private void LateUpdate()
        {
            if (IsOpen) _session.Tick(Time.deltaTime);
        }

        // ---------------- Pazarlık kuralları ----------------

        // Alıcı tipleri: çoğu makul (değerin %85-97'si civarı teklif), bazıları "ölü fiyat" verir, bazıları cömert.
        private void NewBuyer(Listing l)
        {
            int value = Mathf.Max(priceStep, l.Product.EstimatedValue());
            l.BuyerName = BuyerNames[Random.Range(0, BuyerNames.Length)];
            float roll = Random.value;
            float firstOffer;
            if (roll < lowballChance)
            {
                // Ölü fiyatçı: çok düşük başlar, fazla çıkmaz, sabrı az.
                l.BuyerMax = Round(value * Random.Range(0.7f, 0.9f));
                firstOffer = value * Random.Range(0.5f, 0.65f);
                l.Patience = 1;
            }
            else if (roll < lowballChance + generousChance)
            {
                // Cömert: değerin üstüne çıkabilir, sorun çıkarmaz.
                l.BuyerMax = Round(value * Random.Range(1.1f, 1.3f));
                firstOffer = value * Random.Range(0.97f, 1.05f);
                l.Patience = 3;
            }
            else
            {
                // Normal: makul pazarlık; ilk teklif değerin %85'inden aşağı inmez.
                l.BuyerMax = Round(value * Random.Range(0.95f, 1.2f));
                firstOffer = Mathf.Max(value * 0.85f, l.BuyerMax * Random.Range(0.88f, 0.96f));
                l.Patience = Random.Range(2, 4);
            }

            if (l.Asking <= l.BuyerMax)
            {
                l.Offer = l.Asking;
                Say(l, l.BuyerName + ": \"Merhaba, " + Money(l.Asking) + "'ye alırım, hâlâ satılık mı?\"");
            }
            else
            {
                l.Offer = Mathf.Min(l.Asking - priceStep, Round(firstOffer));
                Say(l, l.BuyerName + ": \"" + Money(l.Asking) + " çok. " + Money(l.Offer) + " olur mu?\"");
            }
            l.OfferPending = true;
            _counterPrice = l.Offer;
            ShowToast("Yeni mesaj: " + l.Name + " için " + Money(l.Offer) + " teklif — bilgisayara bak");
        }

        private void Accept(Listing l)
        {
            if (!l.OfferPending) return;
            int price = l.Offer;
            Sell(l, price, l.BuyerName + " ödemeyi yaptı.");
        }

        private void Counter(Listing l, int price)
        {
            if (!l.OfferPending) return;
            price = Mathf.Max(priceStep, price);
            Say(l, "Sen: \"" + Money(price) + " olur.\"");
            if (price <= l.BuyerMax)
            {
                Sell(l, price, l.BuyerName + ": \"Tamam, anlaştık.\"");
                return;
            }
            l.Patience--;
            if (l.Patience <= 0)
            {
                Say(l, l.BuyerName + ": \"Çok pahalı, vazgeçtim.\"");
                BuyerLeaves(l);
                return;
            }
            // Alıcı yarı yola gelir ama içinden geçen fiyatı aşmaz.
            int next = Mathf.Min(l.BuyerMax, Round((l.Offer + price) * 0.5f));
            if (next <= l.Offer) next = Mathf.Min(l.BuyerMax, l.Offer + priceStep);
            l.Offer = next;
            _counterPrice = next;
            Say(l, l.BuyerName + ": \"" + Money(l.Offer) + " son teklifim" + (l.Patience == 1 ? ", daha fazla veremem." : ".") + "\"");
        }

        private void Reject(Listing l)
        {
            if (!l.OfferPending) return;
            Say(l, "Sen: \"Bu fiyata olmaz.\"");
            BuyerLeaves(l);
        }

        private void BuyerLeaves(Listing l)
        {
            l.BuyerName = null;
            l.OfferPending = false;
            l.NextMessageAt = Time.time + Random.Range(messageDelaySec.x, messageDelaySec.y);
            _message.text = "Alıcı gitti. Yeni mesaj bekleniyor.";
            Redraw();
        }

        private void Sell(Listing l, int price, string line)
        {
            _wallet.Add(price);
            Debug.Log($"[İlan] {l.Name} satıldı: {Money(price)} (alıcının sınırı {Money(l.BuyerMax)}, gerçek hâl {l.Product.Condition})");
            DayStats.Record(DayStats.Kind.Satildi);
            if (_reputation != null) _reputation.OnSold(l.Product); // Şüphe/ün: ürün yok edilmeden önce.
            if (l.Product.IsHeld) l.Product.GetComponent<Pickup>().Drop(); // Elindeyse önce bırak (elde yok olan eşya kalmasın).
            Destroy(l.Product.gameObject); // Kargoya verildi.
            _listings.Remove(l);
            if (_selected == l) _selected = FirstPendingOrFirst();
            _message.text = "<color=#66bb6a>Satıldı: " + l.Name + " — " + Money(price) + ". " + line + "</color>";
            Redraw();
        }

        private void Say(Listing l, string line)
        {
            l.Log.Add(line);
            if (l.Log.Count > 6) l.Log.RemoveAt(0);
            if (IsOpen) Redraw();
        }

        private void CreateListing()
        {
            if (_draftProduct == null || _listings.Count >= maxListings) return;
            var l = new Listing
            {
                Product = _draftProduct,
                Name = _draftProduct.DisplayName,
                Asking = _draftPrice,
                NextMessageAt = Time.time + Random.Range(messageDelaySec.x, messageDelaySec.y),
            };
            l.Log.Add("İlan yayında: " + Money(_draftPrice) + ". Mesaj bekleniyor...");
            _listings.Add(l);
            _selected = l;
            _draftProduct = null;
            _message.text = "İlan yayında. Alıcılar birazdan yazar; bilgisayarı kapatabilirsin.";
            Redraw();
        }

        private void RemoveListing(Listing l)
        {
            _listings.Remove(l);
            if (_selected == l) _selected = FirstPendingOrFirst();
            _message.text = "İlan kaldırıldı.";
            Redraw();
        }

        private bool IsListed(ProductInstance p)
        {
            for (int i = 0; i < _listings.Count; i++) if (_listings[i].Product == p) return true;
            return false;
        }

        private Listing FirstPendingOrFirst()
        {
            for (int i = 0; i < _listings.Count; i++) if (_listings[i].OfferPending) return _listings[i];
            return _listings.Count > 0 ? _listings[0] : null;
        }

        // Satılabilecek ürünler: rafta (depoda) duran, senin malın (satıcının değil), elde değil, ilanda değil, hurda değil.
        // Depo binası gelene kadar raf depo sayılır. O(ürün × raf + n log n), ~20 × 4.
        private void CollectCandidates()
        {
            _candidates.Clear();
            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                ProductInstance p = all[i];
                if (p == null || p.Data == null || p.IsHeld || IsListed(p)) continue;
                if (p.TryGetComponent(out ForSaleTag sale) && sale.Active) continue;
                if (p.ShownCondition == ProductCondition.Hurda) continue; // Hurda satılmaz; ancak sökülür.
                if (StorageZone.Find(p.transform.position) == null) continue; // Sadece raftaki (depodaki) mal satılır.
                if (p.EstimatedValue() <= 0) continue;
                _candidates.Add(p);
            }
            _candidates.Sort(ByListingOrder);
        }

        // Satış listesinde önce satmaya hazır olanlar: sağlam, tamirli, sonra sahte/çakma, en son bozuk.
        private static readonly System.Comparison<ProductInstance> ByListingOrder = (a, b) =>
        {
            int order = ListingRank(a).CompareTo(ListingRank(b));
            return order != 0 ? order : b.EstimatedValue().CompareTo(a.EstimatedValue());
        };

        private static int ListingRank(ProductInstance p)
        {
            switch (p.ShownCondition)
            {
                case ProductCondition.Saglam: return 0;
                case ProductCondition.Tamirli: return 1;
                case ProductCondition.Sahte: return 2;
                default: return 3; // Bozuk
            }
        }

        private int Round(float value) => Mathf.Max(priceStep, Mathf.RoundToInt(value / priceStep) * priceStep);

        private static string Money(int amount) => MoneyFormat.Format(amount);

        private void ShowToast(string text)
        {
            if (IsOpen) return;
            _toast.text = text;
            _toast.enabled = true;
            _toastUntil = Time.time + toastSeconds;
        }

        // ---------------- Arayüz ----------------

        private void Redraw()
        {
            ProtoUi.Clear(_left);
            ProtoUi.Clear(_right);
            DrawNewListing();
            DrawListings();
            DrawConversation();
        }

        private void DrawNewListing()
        {
            Header(_left, "YENİ İLAN  (" + _listings.Count + "/" + maxListings + ")");
            if (_listings.Count >= maxListings)
            {
                Line(_left, "En fazla " + maxListings + " ilan. Biri satılınca yer açılır.", 17);
                return;
            }
            if (_draftProduct != null)
            {
                Line(_left, _draftProduct.DisplayName + "  (" + _draftProduct.ConditionLabel() + ")", 19);
                Line(_left, "Tahmini değer: ~" + Money(_draftProduct.EstimatedValue()), 17);
                PriceStepper(_left, _draftPrice, v => { _draftPrice = v; Redraw(); });
                var row = Row(_left, 44f);
                Wide(ProtoUi.Button(row, "İLANA KOY", new Color(0.2f, 0.55f, 0.3f), CreateListing));
                Wide(ProtoUi.Button(row, "Vazgeç", new Color(0.35f, 0.25f, 0.25f), () => { _draftProduct = null; Redraw(); }));
                return;
            }
            CollectCandidates();
            if (_candidates.Count == 0)
            {
                Line(_left, "Rafta satılacak ürün yok. Satmak istediğin ürünü rafa koy (raf = depo).", 17);
                return;
            }
            int shown = Mathf.Min(_candidates.Count, 7);
            for (int i = 0; i < shown; i++)
            {
                ProductInstance p = _candidates[i];
                string label = p.DisplayName + "  ·  " + p.ConditionLabel() + "  ·  ~" + Money(p.EstimatedValue());
                Button b = ProtoUi.Button(_left, label, new Color(0.25f, 0.3f, 0.4f), () =>
                {
                    _draftProduct = p;
                    _draftPrice = Round(p.EstimatedValue() * 1.1f);
                    Redraw();
                });
                b.gameObject.AddComponent<LayoutElement>().minHeight = 38f;
                b.GetComponentInChildren<Text>().fontSize = 16;
            }
            if (_candidates.Count > shown) Line(_left, "+" + (_candidates.Count - shown) + " ürün daha", 15);
        }

        private void DrawListings()
        {
            Header(_right, "İLANLARIM");
            if (_listings.Count == 0)
            {
                Line(_right, "Henüz ilan yok.", 17);
                return;
            }
            for (int i = 0; i < _listings.Count; i++)
            {
                Listing l = _listings[i];
                _sb.Clear();
                _sb.Append(l == _selected ? "> " : "").Append(l.Name).Append("  ·  ").Append(Money(l.Asking));
                _sb.Append(l.OfferPending ? "  ·  TEKLİF: " + Money(l.Offer) : "  ·  mesaj bekleniyor");
                Color c = l.OfferPending ? new Color(0.55f, 0.4f, 0.15f) : new Color(0.25f, 0.3f, 0.35f);
                Button b = ProtoUi.Button(_right, _sb.ToString(), c, () => { _selected = l; _counterPrice = l.Offer; Redraw(); });
                b.gameObject.AddComponent<LayoutElement>().minHeight = 38f;
                b.GetComponentInChildren<Text>().fontSize = 16;
            }
        }

        private void DrawConversation()
        {
            Listing l = _selected;
            if (l == null || !_listings.Contains(l)) return;
            Header(_right, "MESAJLAR: " + l.Name);
            for (int i = 0; i < l.Log.Count; i++) Line(_right, l.Log[i], 16);

            if (l.OfferPending)
            {
                var row = Row(_right, 42f);
                Wide(ProtoUi.Button(row, "KABUL (" + Money(l.Offer) + ")", new Color(0.2f, 0.55f, 0.3f), () => Accept(l)));
                Wide(ProtoUi.Button(row, "REDDET", new Color(0.6f, 0.25f, 0.2f), () => Reject(l)));
                Line(_right, "Karşı teklif:", 16);
                PriceStepper(_right, _counterPrice, v => { _counterPrice = v; Redraw(); });
                var row2 = Row(_right, 40f);
                Wide(ProtoUi.Button(row2, "KARŞI TEKLİF VER (" + Money(_counterPrice) + ")", new Color(0.3f, 0.35f, 0.55f), () => Counter(l, _counterPrice)));
            }
            var row3 = Row(_right, 36f);
            Wide(ProtoUi.Button(row3, "İlanı kaldır", new Color(0.35f, 0.25f, 0.25f), () => RemoveListing(l)));
        }

        private void PriceStepper(Transform parent, int value, System.Action<int> set)
        {
            var row = Row(parent, 40f);
            AddStep(row, "-500", () => set(Mathf.Max(priceStep, value - 500)));
            AddStep(row, "-50", () => set(Mathf.Max(priceStep, value - priceStep)));
            Text t = ProtoUi.Label(row, 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            t.text = Money(value);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            AddStep(row, "+50", () => set(value + priceStep));
            AddStep(row, "+500", () => set(value + 500));
        }

        private static void AddStep(Transform row, string label, UnityEngine.Events.UnityAction onClick)
        {
            Button b = ProtoUi.Button(row, label, new Color(0.3f, 0.3f, 0.35f), onClick);
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 70f;
        }

        private static void Wide(Button b) => b.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        private static void Header(Transform parent, string text)
        {
            Text t = ProtoUi.Label(parent, 21, FontStyle.Bold, TextAnchor.MiddleLeft);
            t.text = text;
            t.color = new Color(1f, 0.85f, 0.45f);
            t.gameObject.AddComponent<LayoutElement>().minHeight = 32f;
        }

        private static void Line(Transform parent, string text, int size)
        {
            Text t = ProtoUi.Label(parent, size, FontStyle.Normal, TextAnchor.MiddleLeft);
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.gameObject.AddComponent<LayoutElement>().minHeight = size + 10f;
        }

        private static Transform Row(Transform parent, float height)
        {
            var row = new GameObject("Satir", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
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
            _panel = ProtoUi.Panel(transform, "IlanPaneli", new Color(0.08f, 0.1f, 0.14f, 0.96f));
            ProtoUi.Anchor((RectTransform)_panel.transform, 0.08f, 0.08f, 0.92f, 0.92f, 0f, 0f, 0f, 0f);

            Text title = ProtoUi.Label(_panel.transform, 26, FontStyle.Bold, TextAnchor.MiddleLeft);
            title.text = "eldenele.net (prototip)  —  online ilanlar";
            ProtoUi.Anchor(title.rectTransform, 0f, 1f, 1f, 1f, 24f, -54f, -24f, -12f);

            _left = Column("Sol", 0f, 0.48f);
            _right = Column("Sag", 0.52f, 1f);

            _message = ProtoUi.Label(_panel.transform, 19, FontStyle.Normal, TextAnchor.MiddleLeft);
            _message.color = new Color(1f, 0.85f, 0.45f);
            ProtoUi.Anchor(_message.rectTransform, 0f, 0f, 0.75f, 0f, 24f, 14f, -10f, 60f);

            Button close = ProtoUi.Button(_panel.transform, "Kapat (Esc)", new Color(0.35f, 0.25f, 0.25f), Close);
            ProtoUi.Anchor((RectTransform)close.transform, 0.78f, 0f, 1f, 0f, 0f, 14f, -24f, 58f);

            // Bilgisayar kapalıyken gelen teklif bildirimi (ekranın üstünde).
            _toast = ProtoUi.Label(transform, 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            _toast.color = new Color(1f, 0.85f, 0.45f);
            ProtoUi.Anchor(_toast.rectTransform, 0.2f, 1f, 0.8f, 1f, 0f, -90f, 0f, -50f);
        }

        private RectTransform Column(string name, float minX, float maxX)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_panel.transform, false);
            var rt = (RectTransform)go.transform;
            ProtoUi.Anchor(rt, minX, 0f, maxX, 1f, 24f, 70f, -24f, -64f);
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return rt;
        }
    }
}
