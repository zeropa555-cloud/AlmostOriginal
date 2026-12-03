// ============================================================================
// Almost Original: Fake & Flip Simulator · InspectMinigame.cs
// Mekanik: Ürün yoklama: orijinal mi sahte mi? Ele veren 3 detay incelenir, her biri 'normal' ya da
//          'tuhaf'; karar oyuncunun.
// Neden:   Satın alırken kandırılma riskini oyuncunun gözlem becerisine bağlamak için.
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
    /// Ürün yoklama (prototip, gri kutu arayüz): orijinal mi sahte mi?
    /// Ürünün ele veren 3 detayı tek tek incelenir; her biri "normal" ya da "tuhaf" görünür.
    /// İyi yapılmış sahtede az detay ele verir, orijinalde de nadiren yıpranmadan tuhaf görünen olur — karar oyuncunun.
    /// Karar gerçeği değiştirmez; sadece yazıyı ve tahmini değeri. Yanlış kararın bedeli satışta/denetimde gelecek.
    /// Arayüz kodla kurulur; sadece tıklayınca yeniden çizilir (karede iş yok).
    /// </summary>
    public sealed class InspectMinigame : MonoBehaviour
    {
        private const int TellCount = 3;

        private ProductInstance _product;
        private bool _atHome; // Kendi malımız: sonuçlar kesin, belirsiz yok.
        private readonly bool[] _revealed = new bool[TellCount];

        private WorkbenchSession _session;
        private GameObject _panel;
        private Text _title;
        private Text _info;
        private Text _message;
        private RectTransform _content;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            var player = FindAnyObjectByType<FirstPersonController>();
            var interactor = FindAnyObjectByType<Interactor>();
            _session = new WorkbenchSession(player, interactor, 0.35f, 0.45f, 0.3f);
            if (!_session.IsValid)
            {
                Debug.LogError("[InspectMinigame] Oyuncu ya da kamera bulunamadı; yoklama kapalı.", this);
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
            var action = product.GetComponent<InspectAction>();
            if (action == null) action = product.gameObject.AddComponent<InspectAction>();
            action.Init(this);
        }

        // ---------------- Açma / kapama ----------------

        public void Begin(ProductInstance product)
        {
            if (IsOpen || product == null || product.Data == null) return;
            _product = product;
            _atHome = !(product.TryGetComponent(out ForSaleTag sale) && sale.Active);
            for (int i = 0; i < TellCount; i++) _revealed[i] = false;
            IsOpen = true;
            _session.Enter(product.transform);
            _panel.SetActive(true);
            _message.text = "3 detayı da incele.";
            Redraw();
        }

        private void End()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _product = null;
            _panel.SetActive(false);
            _session.Exit();
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) End();
        }

        private void LateUpdate()
        {
            if (IsOpen) _session.Tick(Time.deltaTime);
        }

        // ---------------- Eylemler ----------------

        private void Reveal(int index)
        {
            _revealed[index] = true;
            Redraw();
        }

        // Satıcı fiyatları: doğru "sahte" → sahte değerinden satar; yanlış "sahte" → satıcı alınır, fiyat artar.
        private const float VendorMarkup = 1.15f;
        private const float WrongAccusationPenalty = 1.25f;
        private const float UnclearFakeDiscount = 0.8f; // Kanıt yok ama doğru şüphe: küçük indirim.
        private const int PriceStep = 50;

        private void Decide(AuthenticityVerdict verdict)
        {
            if (_product == null) return;
            ForSaleTag sale = _product.TryGetComponent(out ForSaleTag tag) && tag.Active ? tag : null;
            bool wrongAccusation = verdict == AuthenticityVerdict.Sahte && !_product.IsFake;

            if (wrongAccusation)
            {
                // Yanlış suçlama: ürün orijinal kalır, satıcıdaysa ceza olarak fiyat artar.
                _product.SetVerdict(AuthenticityVerdict.Orijinal);
                string penalty = "";
                if (sale != null)
                {
                    sale.SetPrice(RoundPrice(sale.Price * WrongAccusationPenalty));
                    penalty = " Satıcı alındı, fiyatı " + MoneyFormat.Format(sale.Price) + " yaptı.";
                }
                Finish("<color=#ff8a65>Yanıldın: ürün orijinalmiş." + penalty + "</color>", verdict);
                return;
            }

            _product.SetVerdict(verdict);
            string result;
            if (verdict == AuthenticityVerdict.Sahte)
            {
                if (_product.HasFakeTell)
                {
                    // Kesin kanıt: satıcı sahteyi sahte fiyatına verir.
                    if (sale != null) sale.SetPrice(RoundPrice(_product.EstimatedValue() * VendorMarkup));
                    result = "<color=#66bb6a>Kesin sahte!" + (sale != null ? " Satıcı fiyatı " + MoneyFormat.Format(sale.Price) + " yaptı." : "") + "</color>";
                }
                else
                {
                    // Kanıt yok ama şüphen doğru: satıcı geri adım atar, küçük indirim yapar.
                    if (sale != null) sale.SetPrice(RoundPrice(sale.Price * UnclearFakeDiscount));
                    result = "<color=#66bb6a>Şüphen doğru." + (sale != null
                        ? " Satıcı: \"Tamir görmüş, orijinal parça kullanılmamış olabilir.\" Fiyatı " + MoneyFormat.Format(sale.Price) + " yaptı."
                        : "") + "</color>";
                }
            }
            else
            {
                // "Orijinal" dedin: sahteyse orijinal gibi satabilirsin ama yakalanırsan ceza (denetim mekaniği gelince).
                result = "Orijinal olarak işaretlendi (%" + _product.OriginalChancePct + " emin).";
                if (sale != null) sale.RefreshPrompt();
            }
            Finish(result, verdict);
        }

        private void Finish(string message, AuthenticityVerdict verdict)
        {
            DayStats.Record(DayStats.Kind.Yoklandi);
            // Gerçek sadece konsolda (test için).
            bool correct = (verdict == AuthenticityVerdict.Sahte) == _product.IsFake;
            Debug.Log($"[Yoklama] {_product.DisplayName}: karar {verdict}, gerçek {(_product.IsFake ? "sahte" : "orijinal")} → {(correct ? "doğru" : "YANLIŞ")}");
            ProtoUi.Clear(_content);
            _title.text = "YOKLAMA: " + _product.DisplayName + "  (" + _product.ConditionLabel() + ")";
            _message.text = message + "  (Esc ile çık)";
        }

        private static int RoundPrice(float value) => Mathf.Max(PriceStep, Mathf.RoundToInt(value / PriceStep) * PriceStep);

        // Atölyede belirsiz yok: aletlerimizle gerçeği görürüz.
        private TellResult ShownTell(int i)
        {
            TellResult r = _product.TellAt(i);
            if (!_atHome) return r;
            if (r == TellResult.Belirsiz) return _product.IsFake ? TellResult.Sahte : TellResult.Orijinal;
            // İyi sahte satıcıda kandırır ama atölyede en az bir detay ele verir.
            if (_product.IsFake && i == 0 && !_product.HasFakeTell) return TellResult.Sahte;
            return r;
        }

        private string Tell(int i)
        {
            string[] tells = _product.Data.FakeTells;
            return tells != null && i < tells.Length && !string.IsNullOrEmpty(tells[i]) ? tells[i] : "Detay " + (i + 1);
        }

        // ---------------- Arayüz ----------------

        private void Redraw()
        {
            ProtoUi.Clear(_content);
            _title.text = "YOKLAMA: " + _product.DisplayName + "  (" + _product.ConditionLabel() + ")";
            _info.text = "Ele veren 3 detayı incele. Bir detay bile kesin sahte çıkarsa ürün sahtedir. Belirsizse karar senin: " +
                         "doğru 'sahte' dersen ucuza alırsın, yanlışsa satıcı alınır.";

            int seen = 0;
            bool fakeFound = false;
            for (int i = 0; i < TellCount; i++)
            {
                AddTellRow(i);
                if (!_revealed[i]) continue;
                seen++;
                if (ShownTell(i) == TellResult.Sahte) fakeFound = true;
            }

            if (_atHome)
            {
                // Kendi atölyemizde: 3 detay bakılınca sonuç kesin, karar sorulmaz.
                if (seen < TellCount) return;
                bool isFake = _product.IsFake;
                AuthenticityVerdict truth = isFake ? AuthenticityVerdict.Sahte : AuthenticityVerdict.Orijinal;
                _product.SetVerdict(truth, true);
                Finish(isFake ? "<color=#ff5252>Kesin sonuç: SAHTE.</color>" : "<color=#66bb6a>Kesin sonuç: ORİJİNAL.</color>", truth);
                return;
            }

            if (fakeFound)
            {
                // Kesin kanıt: karar sormaya gerek yok.
                Decide(AuthenticityVerdict.Sahte);
                return;
            }
            if (seen < TellCount) return; // Karar düğmeleri ancak 3 detay da incelenince çıkar.

            _message.text = "Kesin sahte detay yok. Tahmin: %" + _product.OriginalChancePct + " orijinal. Kararın?";
            var row = Row(50f);
            Button original = ProtoUi.Button(row, "ORİJİNAL", new Color(0.2f, 0.5f, 0.3f), () => Decide(AuthenticityVerdict.Orijinal));
            original.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button fake = ProtoUi.Button(row, "SAHTE", new Color(0.6f, 0.25f, 0.2f), () => Decide(AuthenticityVerdict.Sahte));
            fake.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private void AddTellRow(int i)
        {
            var row = Row(46f);
            Text label = ProtoUi.Label(row, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
            label.text = (i + 1) + ". " + Tell(i);
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;

            if (_revealed[i])
            {
                Text result = ProtoUi.Label(row, 20, FontStyle.Normal, TextAnchor.MiddleLeft);
                switch (ShownTell(i))
                {
                    case TellResult.Sahte: result.text = "<color=#ff5252>SAHTE: orijinalinde böyle değil</color>"; break;
                    case TellResult.Belirsiz: result.text = "<color=#ffd54f>Belirsiz: emin olamadın</color>"; break;
                    default: result.text = "<color=#66bb6a>Orijinal görünüyor</color>"; break;
                }
                result.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                return;
            }
            int index = i;
            Button look = ProtoUi.Button(row, "İncele", new Color(0.3f, 0.35f, 0.45f), () => Reveal(index));
            look.gameObject.AddComponent<LayoutElement>().preferredWidth = 140f;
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
            _panel = ProtoUi.Panel(transform, "YoklamaPaneli", new Color(0.06f, 0.07f, 0.09f, 0.92f));
            var rt = (RectTransform)_panel.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 470f);
            rt.anchoredPosition = new Vector2(-30f, 0f);

            _title = ProtoUi.Label(_panel.transform, 24, FontStyle.Bold, TextAnchor.UpperLeft);
            ProtoUi.Anchor(_title.rectTransform, 0f, 1f, 1f, 1f, 22f, -56f, -22f, -16f);
            _info = ProtoUi.Label(_panel.transform, 17, FontStyle.Normal, TextAnchor.UpperLeft);
            _info.color = new Color(0.75f, 0.8f, 0.85f);
            ProtoUi.Anchor(_info.rectTransform, 0f, 1f, 1f, 1f, 22f, -106f, -22f, -58f);

            var content = new GameObject("Icerik", typeof(RectTransform));
            content.transform.SetParent(_panel.transform, false);
            _content = (RectTransform)content.transform;
            ProtoUi.Anchor(_content, 0f, 0f, 1f, 1f, 22f, 120f, -22f, -114f);
            var v = content.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;

            _message = ProtoUi.Label(_panel.transform, 20, FontStyle.Normal, TextAnchor.UpperLeft);
            _message.color = new Color(1f, 0.85f, 0.45f);
            ProtoUi.Anchor(_message.rectTransform, 0f, 0f, 1f, 0f, 22f, 66f, -22f, 112f);

            Button quit = ProtoUi.Button(_panel.transform, "Vazgeç (Esc)", new Color(0.35f, 0.25f, 0.25f), End);
            ProtoUi.Anchor((RectTransform)quit.transform, 0.6f, 0f, 1f, 0f, 0f, 16f, -22f, 58f);
        }
    }
}
