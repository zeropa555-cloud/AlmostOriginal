// ============================================================================
// Almost Original: Fake & Flip Simulator · ShopFront.cs
// Mekanik: Dükkân satışı: vitrine konan ürünleri gelen müşteriler alır; kasada fiyat ayarlanır,
//          fiyat müşterinin gözündeki değere göre kabul edilir.
// Neden:   Online ilana alternatif ikinci bir satış yolu: daha hızlı ama fiyat kontrolü farklı.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Day;
using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Shop
{
    /// <summary>
    /// Dükkân satışı v0 (prototip, gri kutu): vitrine konan ürünleri gelen müşteriler alır.
    /// - Kasada [E]: vitrindeki ürünlerin fiyatını ayarla (varsayılan: tahmini değer + %15).
    /// - Dükkân açıkken (09:00 - kapanış saati) arada bir müşteri kapıdan girer, vitrinden bir ürüne bakar.
    ///   Fiyat, müşterinin gözündeki değerin altındaysa alır: para kasaya, ürün gider; pahalıysa söylenip çıkar.
    /// - Müşteri gri kutu kapsül; yürüyüş düz çizgi (gezinme ağı yok), çarpışmasız. Üstünde konuşma balonu.
    /// Kare başına iş: müşteri başına O(1) hareket; vitrin taraması sadece müşteri karar verirken ve ekran açılınca.
    /// </summary>
    public sealed class ShopFront : MonoBehaviour
    {
        [Header("Müşteri")]
        [SerializeField] private Vector2 spawnIntervalSec = new Vector2(25f, 50f);
        [SerializeField] private int maxCustomers = 2;
        [SerializeField] private float walkSpeedMps = 1.4f;
        [Tooltip("Müşterinin ödeyebileceği en yüksek fiyat = tahmini değer × bu aralıktan rastgele.")]
        [SerializeField] private Vector2 payRange = new Vector2(0.95f, 1.35f);
        [Tooltip("Dükkân bu saatten sonra müşteri almaz (24 üstü gece yarısından sonrası).")]
        [SerializeField] private float lastCustomerHour = 21f;

        [Header("Yol (dünya konumu)")]
        [SerializeField] private Vector3 streetPoint = new Vector3(0f, 0f, -8f);
        [SerializeField] private Vector3 doorPoint = new Vector3(0f, 0f, -5f);
        [SerializeField] private Vector3 insidePoint = new Vector3(0f, 0f, -3.8f);

        [Header("Fiyat")]
        [SerializeField] private float defaultMarkup = 1.15f;
        [SerializeField] private int priceStep = 50;

        private sealed class Customer
        {
            public Transform Body;
            public TextMesh Bubble;
            public readonly List<Vector3> Path = new List<Vector3>(6);
            public int Next;
            public float WaitUntil;
            public ProductInstance Target;
            public bool Decided;
            public bool Bought;
            public float BubbleUntil;
        }

        private readonly List<Customer> _customers = new List<Customer>(4);
        private readonly Dictionary<ProductInstance, int> _prices = new Dictionary<ProductInstance, int>(16);
        private readonly HashSet<ProductInstance> _reserved = new HashSet<ProductInstance>();
        private readonly List<ProductInstance> _onDisplay = new List<ProductInstance>(16);
        private float _nextSpawn;
        private Wallet _wallet;
        private Reputation _reputation;
        private DayCycle _day;
        private ShopRegister _register;
        private Material _customerMat;
        private Transform _cam;

        private FirstPersonController _player;
        private Interactor _interactor;
        private GameObject _panel;
        private RectTransform _list;
        private Text _info;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            _reputation = FindAnyObjectByType<Reputation>();
            _day = FindAnyObjectByType<DayCycle>();
            _player = FindAnyObjectByType<FirstPersonController>();
            _interactor = FindAnyObjectByType<Interactor>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null) _customerMat = new Material(shader) { color = new Color(0.55f, 0.6f, 0.75f) };
            EnsureUiInput();
            BuildUi();
            _panel.SetActive(false);
            _nextSpawn = Time.time + 15f;
        }

        private void Start() => _register = FindAnyObjectByType<ShopRegister>();

        private void Update()
        {
            if (IsOpen)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
            }
            TrySpawn();
            for (int i = _customers.Count - 1; i >= 0; i--) Tick(_customers[i], i);
        }

        // ---------------- Müşteriler ----------------

        private bool ShopOpenNow => _day == null || (!_day.SummaryOpen && _day.Hour < lastCustomerHour);

        private void TrySpawn()
        {
            if (Time.time < _nextSpawn) return;
            _nextSpawn = Time.time + Random.Range(spawnIntervalSec.x, spawnIntervalSec.y);
            if (!ShopOpenNow || _customers.Count >= maxCustomers || _register == null) return;
            CollectDisplay();
            if (_onDisplay.Count == 0) return; // Vitrin boşsa kimse gelmez.
            SpawnCustomer();
        }

        private void SpawnCustomer()
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Musteri";
            Destroy(body.GetComponent<Collider>()); // Oyuncuyu ve eşyaları itmesin.
            if (_customerMat != null) body.GetComponent<Renderer>().sharedMaterial = _customerMat;
            body.transform.position = streetPoint + Vector3.up;

            var bubbleGo = new GameObject("Balon");
            bubbleGo.transform.SetParent(body.transform, false);
            bubbleGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            TextMesh bubble = bubbleGo.AddComponent<TextMesh>();
            bubble.anchor = TextAnchor.MiddleCenter;
            bubble.alignment = TextAlignment.Center;
            bubble.characterSize = 0.035f;
            bubble.fontSize = 48;
            bubble.color = Color.white;

            var c = new Customer { Body = body.transform, Bubble = bubble };
            c.Path.Add(doorPoint);
            c.Path.Add(insidePoint);
            // Vitrinin önüne: vitrindeki rastgele bir ürüne doğru yürür (karar orada verilir).
            ProductInstance pick = PickFreeItem();
            c.Target = pick;
            if (pick != null) _reserved.Add(pick);
            c.Path.Add(pick != null ? StandPoint(pick.transform.position) : insidePoint);
            _customers.Add(c);
            Say(c, "Merhaba!", 2f);
        }

        private void Tick(Customer c, int index)
        {
            if (c.Body == null) { _customers.RemoveAt(index); return; }
            FaceCamera(c.Bubble.transform);
            if (c.BubbleUntil > 0f && Time.time > c.BubbleUntil) { c.Bubble.text = ""; c.BubbleUntil = 0f; }
            if (Time.time < c.WaitUntil) return;

            if (c.Next >= c.Path.Count)
            {
                if (!c.Decided) { Decide(c); return; }
                Release(c);
                Destroy(c.Body.gameObject); // Sokağa çıktı.
                _customers.RemoveAt(index);
                return;
            }
            Vector3 target = c.Path[c.Next] + Vector3.up;
            Vector3 pos = Vector3.MoveTowards(c.Body.position, target, walkSpeedMps * Time.deltaTime);
            Vector3 dir = target - c.Body.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) c.Body.rotation = Quaternion.LookRotation(dir);
            c.Body.position = pos;
            if ((pos - target).sqrMagnitude < 0.0004f) c.Next++;
        }

        // Vitrinin önünde: ürün hâlâ orada mı, fiyatı uygun mu?
        private void Decide(Customer c)
        {
            c.Decided = true;
            ProductInstance p = c.Target;
            bool stillThere = p != null && !p.IsHeld && ShopDisplayZone.IsOnDisplay(p.transform.position);
            if (!stillThere)
            {
                Say(c, "Hmm, bir şey kalmamış...", 2.5f);
            }
            else
            {
                int price = PriceOf(p);
                int maxPay = Mathf.RoundToInt(p.EstimatedValue() * Random.Range(payRange.x, payRange.y));
                if (price <= maxPay) Buy(c, p, price);
                else Say(c, price > maxPay * 1.3f ? "Bu fiyata mı? Yok artık!" : "Biraz pahalı...", 3f);
            }
            Release(c);
            // Çıkış: kasaya uğra (aldıysa), sonra kapı ve sokak.
            c.Path.Clear();
            c.Next = 0;
            if (c.Bought && _register != null) c.Path.Add(StandPoint(_register.transform.position));
            c.Path.Add(insidePoint);
            c.Path.Add(doorPoint);
            c.Path.Add(streetPoint);
            c.WaitUntil = Time.time + 1.5f;
        }

        private void Buy(Customer c, ProductInstance p, int price)
        {
            if (_wallet != null) _wallet.Add(price);
            DayStats.Record(DayStats.Kind.Satildi);
            DayStats.Record(DayStats.Kind.DukkandaSatildi);
            if (_reputation != null) _reputation.OnSold(p); // Şüphe/ün: ürün yok edilmeden önce.
            Debug.Log($"[Dükkân] {p.DisplayName} satıldı: {MoneyFormat.Format(price)} (gerçek hâl {p.Condition})");
            Say(c, "Bunu alıyorum!\n<color=#81c784>+" + MoneyFormat.Format(price) + "</color>", 3f);
            _prices.Remove(p);
            _reserved.Remove(p);
            Destroy(p.gameObject);
            c.Target = null;
            c.Bought = true; // Aldı: çıkarken kasaya uğrar.
            if (IsOpen) Redraw();
        }

        private void Release(Customer c)
        {
            if (c.Target != null) _reserved.Remove(c.Target);
        }

        private ProductInstance PickFreeItem()
        {
            CollectDisplay();
            int free = 0;
            for (int i = 0; i < _onDisplay.Count; i++) if (!_reserved.Contains(_onDisplay[i])) free++;
            if (free == 0) return null;
            int pick = Random.Range(0, free);
            for (int i = 0; i < _onDisplay.Count; i++)
            {
                if (_reserved.Contains(_onDisplay[i])) continue;
                if (pick-- == 0) return _onDisplay[i];
            }
            return null;
        }

        // Vitrindeki satılabilir ürünler: elde değil, hurda değil, değeri var, satıcının malı değil. O(ürün × vitrin).
        private void CollectDisplay()
        {
            _onDisplay.Clear();
            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                ProductInstance p = all[i];
                if (p == null || p.Data == null || p.IsHeld) continue;
                if (p.TryGetComponent(out ForSaleTag sale) && sale.Active) continue;
                if (p.ShownCondition == ProductCondition.Hurda || p.EstimatedValue() <= 0) continue;
                if (!ShopDisplayZone.IsOnDisplay(p.transform.position)) continue;
                _onDisplay.Add(p);
            }
        }

        // Hedefin 0.9 m önü, odanın ortasına doğru (müşteri vitrinin içine girmesin).
        private Vector3 StandPoint(Vector3 target)
        {
            Vector3 flat = new Vector3(target.x, 0f, target.z);
            Vector3 toCenter = new Vector3(insidePoint.x, 0f, insidePoint.z) - flat;
            if (toCenter.sqrMagnitude < 0.01f) return flat;
            return flat + toCenter.normalized * 0.9f;
        }

        private void Say(Customer c, string text, float seconds)
        {
            c.Bubble.text = text;
            c.BubbleUntil = Time.time + seconds;
        }

        private void FaceCamera(Transform t)
        {
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_cam != null) t.rotation = Quaternion.LookRotation(t.position - _cam.position, Vector3.up);
        }

        private int PriceOf(ProductInstance p)
        {
            if (_prices.TryGetValue(p, out int price)) return price;
            return Round(p.EstimatedValue() * defaultMarkup);
        }

        private int Round(float value) => Mathf.Max(priceStep, Mathf.RoundToInt(value / priceStep) * priceStep);

        // ---------------- Kasa ekranı (fiyat ayarı) ----------------

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (_player != null) _player.InputLocked = true;
            if (_interactor != null) { _interactor.ClearPrompt(); _interactor.enabled = false; }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _panel.SetActive(true);
            Redraw();
        }

        private void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _panel.SetActive(false);
            if (_player != null) _player.InputLocked = false;
            if (_interactor != null) _interactor.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Redraw()
        {
            ProtoUi.Clear(_list);
            CollectDisplay();
            string hours = ShopOpenNow ? "<color=#81c784>Dükkân açık</color>" : "<color=#ff8a65>Dükkân kapalı (müşteri gelmez)</color>";
            _info.text = hours + "   ·   Müşteri, ürünün tahmini değerinin %95-135'i arasını öder; üstü pahalı gelir.";
            if (_onDisplay.Count == 0)
            {
                Text empty = ProtoUi.Label(_list, 19, FontStyle.Normal, TextAnchor.MiddleLeft);
                empty.text = "Vitrinde ürün yok. Satmak istediğin ürünü kapının yanındaki vitrine koy.";
                empty.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
                return;
            }
            for (int i = 0; i < _onDisplay.Count && i < 8; i++)
            {
                ProductInstance p = _onDisplay[i];
                var row = new GameObject("Satir", typeof(RectTransform));
                row.transform.SetParent(_list, false);
                var h = row.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 6f;
                h.childControlWidth = true;
                h.childControlHeight = true;
                h.childForceExpandWidth = false;
                row.AddComponent<LayoutElement>().minHeight = 42f;

                Text name = ProtoUi.Label(row.transform, 17, FontStyle.Normal, TextAnchor.MiddleLeft);
                name.text = p.DisplayName + "  <color=#90a4ae>(" + p.ConditionLabel() + ")</color>\n<size=14>~" + MoneyFormat.Format(p.EstimatedValue()) + "</size>";
                name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                ProductInstance item = p;
                AddStep(row.transform, "-250", () => Change(item, -250));
                AddStep(row.transform, "-50", () => Change(item, -priceStep));
                Text price = ProtoUi.Label(row.transform, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
                price.text = MoneyFormat.Format(PriceOf(p));
                price.color = new Color(1f, 0.85f, 0.45f);
                price.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;
                AddStep(row.transform, "+50", () => Change(item, priceStep));
                AddStep(row.transform, "+250", () => Change(item, 250));
            }
        }

        private void Change(ProductInstance p, int delta)
        {
            if (p == null) return;
            _prices[p] = Mathf.Max(priceStep, PriceOf(p) + delta);
            Redraw();
        }

        private static void AddStep(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            Button b = ProtoUi.Button(parent, label, new Color(0.25f, 0.3f, 0.4f), onClick);
            b.GetComponentInChildren<Text>().fontSize = 16;
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 58f;
        }

        private void EnsureUiInput()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUi()
        {
            _panel = ProtoUi.Panel(transform, "KasaPaneli", new Color(0.06f, 0.07f, 0.09f, 0.94f));
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(860f, 620f);

            Text title = ProtoUi.Label(_panel.transform, 28, FontStyle.Bold, TextAnchor.UpperLeft);
            title.text = "KASA · Vitrin fiyatları";
            ProtoUi.Anchor(title.rectTransform, 0f, 1f, 1f, 1f, 24f, -60f, -24f, -18f);
            _info = ProtoUi.Label(_panel.transform, 16, FontStyle.Normal, TextAnchor.UpperLeft);
            _info.color = new Color(0.75f, 0.8f, 0.85f);
            ProtoUi.Anchor(_info.rectTransform, 0f, 1f, 1f, 1f, 24f, -100f, -24f, -62f);

            var listGo = new GameObject("Liste", typeof(RectTransform));
            listGo.transform.SetParent(_panel.transform, false);
            _list = (RectTransform)listGo.transform;
            ProtoUi.Anchor(_list, 0f, 0f, 1f, 1f, 24f, 80f, -24f, -110f);
            var v = listGo.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6f;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;

            Button close = ProtoUi.Button(_panel.transform, "Kapat (Esc)", new Color(0.35f, 0.25f, 0.25f), Close);
            ProtoUi.Anchor((RectTransform)close.transform, 0.65f, 0f, 1f, 0f, 0f, 20f, -24f, 64f);
        }
    }
}
