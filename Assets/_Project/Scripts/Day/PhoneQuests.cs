// ============================================================================
// Almost Original: Fake & Flip Simulator · PhoneQuests.cs
// Mekanik: Telefon ve öğretici görev zinciri: Dayı mesaj atar, her mesaj bir görev verir; görev
//          yapılınca sıradaki gelir. [T] telefonu açar.
// Neden:   Oyunu metin duvarı olmadan, hikâyenin içinden adım adım öğretmek için.
// ============================================================================

using System.Collections.Generic;
using System.Text;
using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AlmostOriginal.Day
{
    /// <summary>
    /// Telefon ve öğretici görev zinciri v0 (prototip). Dayı mesaj atar, her mesaj bir görev verir;
    /// görev yapılınca (sistemlerin sayaçlarından anlaşılır) kısa bir süre sonra sıradaki mesaj gelir.
    /// Sol üstte o anki görev yazar; [T] telefonu açar/kapatır (hareket etmeye devam edebilirsin).
    /// Görev kontrolü saniyede 4 kez, O(1). Yazılar sadece değişince yeniden kurulur.
    /// </summary>
    public sealed class PhoneQuests : MonoBehaviour
    {
        [SerializeField] private float checkIntervalSec = 0.25f;
        [SerializeField] private float nextMessageDelaySec = 1.5f;
        [SerializeField] private float toastSeconds = 4f;
        [SerializeField] private int maxVisibleMessages = 7;

        private delegate bool Condition(PhoneQuests q);

        private readonly struct Step
        {
            public readonly string Message;
            public readonly string Task;
            public readonly Condition Done;

            public Step(string message, string task, Condition done)
            {
                Message = message;
                Task = task;
                Done = done;
            }
        }

        private static readonly Step[] Steps =
        {
            new Step("Hoş geldin yeğenim! Dükkân artık senin. Atölyede eski mallar var, önce bir tanesini eline al bakalım.",
                "Bir ürünü eline al  (bak + E)", q => q._interactor != null && q._interactor.Held != null),
            new Step("Tamir etmeden önce bak bakalım orijinal mi? Sahteye emek harcamaya değmez. Ürüne F ile yokla; atölyede sonuç kesin çıkar.",
                "Bir ürünü yokla  (F)", _ => DayStats.Total(DayStats.Kind.Yoklandi) > 0),
            new Step("Aferin. Şimdi bozuk bir ürünü sol arkadaki tamir tezgâhına koy, F ile tamir et. Önce test et, arızalıya kadar sök.",
                "Bozuk bir ürünü tamir et  (tamir tezgâhı + F)", _ => DayStats.Total(DayStats.Kind.TamirEdildi) > 0),
            new Step("Eline sağlık! Şimdi sat: ürünü rafa koy (raf bizim depomuz), sonra köşedeki bilgisayardan ilana koy, alıcıyla pazarlık et.",
                "Ürünü rafa koy, online ilandan sat  (bilgisayar + E)", _ => DayStats.Total(DayStats.Kind.Satildi) > 0),
            new Step("Bir de dükkânımız var! Kapının yanındaki vitrine bir ürün koy, kasadan fiyatını ayarla. Mahalleden müşteri gelir; fiyat uygunsa alır, pahalıysa söylenip gider.",
                "Vitrine ürün koy, dükkânda müşteriye sat  (kasa + E: fiyat)", _ => DayStats.Total(DayStats.Kind.DukkandaSatildi) > 0),
            new Step("İlk paran hayırlı olsun! Mal lazım: kapının önündeki kamyonetle yolun sonundaki bit pazarına git. Etikette 'belirsiz' yazan mal orijinal de olabilir sahte de, dikkat et! Almadan önce F ile yokla, sonra birini al.",
                "Bit pazarından 'belirsiz' bir ürün al  (yokla F, al E)",
                _ => DayStats.Total(DayStats.Kind.SatinAlindi) > 0),
            new Step("Tezgâhta bir de etiketinde 'sahte' yazan var, onu da al. Ucuzdur; atölyede söküp parçalarını kullanırız. İkisini de kamyonetin kasasına koy.",
                "Bit pazarından 'sahte' yazan ürünü al  (E)", _ => DayStats.Total(DayStats.Kind.SahteAlindi) > 0),
            new Step("Bir sır vereyim... Alet panosundan kendi 'çakma' ürünümüzü yapabiliriz. Farklı isimle, orijinale benzer.",
                "Bir çakma üret  (alet panosu + E)", _ => DayStats.Total(DayStats.Kind.CakmaUretildi) > 0),
            new Step("Bir de söküm var: pazardan aldığın sahteyi (ya da bir hurdayı) tamir tezgâhında G ile sök, parçaları tamirde kullanırsın.",
                "Bir ürünü sök  (tamir tezgâhı + G)", _ => DayStats.Total(DayStats.Kind.Sokuldu) > 0),
            new Step("Yoruldun, akşam oldu. Kapının yanındaki kepenk düğmesiyle dükkânı kapat, günün hesabına bak.",
                "Günü bitir  (kepenk düğmesi + E)", q => q._day != null && q._day.Day >= 2),
            new Step("Artık işi biliyorsun yeğenim. Ama dikkat: çok sahte satarsan mahallede söz olur, denetim gelir. Kolay gelsin!",
                null, null),
        };

        private Interactor _interactor;
        private DayCycle _day;
        private int _step = -1;
        private float _nextCheck;
        private float _messageAt;
        private bool _waitingMessage = true;
        private readonly List<string> _messages = new List<string>(16);
        private readonly StringBuilder _sb = new StringBuilder(512);

        private Text _taskLine;
        private GameObject _phone;
        private Text _phoneText;
        private Text _toast;
        private float _toastUntil;
        private int _unread;
        private bool _hiddenByScreen;
        private bool _repairHintGiven;
        private const int RepairStep = 2; // Bir mini oyun/ekran açılınca telefon geçici gizlenir, kapanınca geri gelir.
        private const int MarketStep = 5; // Bu mesaj gelince bit pazarına etiketinde "sahte" yazan bir ürün konur.

        private void Awake()
        {
            _interactor = FindAnyObjectByType<Interactor>();
            _day = FindAnyObjectByType<DayCycle>();
            BuildUi();
            _phone.SetActive(false);
            _toast.enabled = false;
            _messageAt = Time.time + 2f; // İlk mesaj oyun başlayınca birkaç saniye sonra.
            RefreshTaskLine();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            // Mini oyun ya da ekran açıkken (etkileşim kapalı) telefon üstüne binmesin.
            bool screenOpen = _interactor != null && !_interactor.isActiveAndEnabled;
            if (screenOpen && _phone.activeSelf) { _phone.SetActive(false); _hiddenByScreen = true; }
            else if (!screenOpen && _hiddenByScreen) { _phone.SetActive(true); _hiddenByScreen = false; RefreshPhone(); }
            if (!screenOpen && keyboard != null && keyboard.tKey.wasPressedThisFrame) TogglePhone();
            float now = Time.time;
            if (_toast.enabled && now >= _toastUntil) _toast.enabled = false;

            if (_waitingMessage)
            {
                if (now >= _messageAt) DeliverNext();
                return;
            }
            if (now < _nextCheck || _step < 0 || _step >= Steps.Length) return;
            _nextCheck = now + checkIntervalSec;
            if (_step == RepairStep && !_repairHintGiven) CheckRepairHint();
            Condition done = Steps[_step].Done;
            if (done == null || !done(this)) return;
            Debug.Log("[Görev] Tamamlandı: " + Steps[_step].Task);
            _waitingMessage = true;
            _messageAt = now + nextMessageDelaySec;
            _taskLine.text = "<color=#66bb6a>Görev tamam!</color>   [T] Telefon";
        }

        private void DeliverNext()
        {
            _waitingMessage = false;
            _step++;
            if (_step >= Steps.Length) return;
            if (_step == MarketStep) PlaceTutorialFake();
            AddMessage(Steps[_step].Message);
        }

        // Bit pazarı = atölyeden (oyuncunun başlangıcından) en uzaktaki satıcı tezgâhı. O(tezgâh), birkaç tane.
        private void PlaceTutorialFake()
        {
            Vector3 home = _interactor != null ? _interactor.transform.position : Vector3.zero;
            VendorStall[] stalls = FindObjectsByType<VendorStall>(FindObjectsSortMode.None);
            System.Array.Sort(stalls, (a, b) =>
                (b.transform.position - home).sqrMagnitude.CompareTo((a.transform.position - home).sqrMagnitude));
            for (int i = 0; i < stalls.Length; i++) if (stalls[i].PlaceTutorialFake()) return;
            Debug.LogWarning("[Görev] Bit pazarına öğretici sahte ürün konamadı (tezgâhta sahtesi yapılabilen ürün yok).", this);
        }

        // Tamir görevinde oyuncu tezgâha bozuk olmayan bir ürün koyduysa Dayı uyarır (bir kez). O(ürün), ~20.
        private void CheckRepairHint()
        {
            bool wrongOnBench = false;
            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                ProductInstance p = all[i];
                if (p == null || p.IsHeld || !RepairBenchZone.IsOnBench(p.transform.position)) continue;
                if (p.ShownCondition == ProductCondition.Bozuk) return; // Doğru ürün tezgâhta.
                wrongOnBench = true;
            }
            if (!wrongOnBench) return;
            _repairHintGiven = true;
            AddMessage("Yeğenim o ürün bozuk değil, tamire gerek yok. Envantere bak (Tab): yanında 'bozuk %' yazan birini seç, onu tezgâha koy.");
        }

        private void AddMessage(string text)
        {
            _messages.Add(text);
            if (_messages.Count > 20) _messages.RemoveAt(0);
            if (!_phone.activeSelf)
            {
                _unread++;
                _toast.text = "Yeni mesaj: Dayı   — telefonu aç [T]";
                _toast.enabled = true;
                _toastUntil = Time.time + toastSeconds;
            }
            RefreshPhone();
            RefreshTaskLine();
        }

        private void TogglePhone()
        {
            bool open = !_phone.activeSelf;
            _phone.SetActive(open);
            if (open)
            {
                _unread = 0;
                _toast.enabled = false;
                RefreshPhone();
            }
            RefreshTaskLine();
        }

        private void RefreshTaskLine()
        {
            string task = _step >= 0 && _step < Steps.Length ? Steps[_step].Task : null;
            string phone = _unread > 0 ? "[T] Telefon (" + _unread + " yeni)" : "[T] Telefon";
            _taskLine.text = task != null ? "Görev: " + task + "     " + phone : phone;
        }

        private void RefreshPhone()
        {
            _sb.Clear();
            int start = Mathf.Max(0, _messages.Count - maxVisibleMessages);
            for (int i = start; i < _messages.Count; i++)
                _sb.Append(i == _messages.Count - 1 ? "<color=#ffffff>" : "<color=#b0bec5>").Append(_messages[i]).Append("</color>\n\n");
            if (_step >= 0 && _step < Steps.Length && Steps[_step].Task != null)
                _sb.Append("<color=#ffd54f>Görev: ").Append(Steps[_step].Task).Append("</color>");
            _phoneText.text = _sb.ToString();
        }

        private void BuildUi()
        {
            _taskLine = ProtoUi.Label(transform, 20, FontStyle.Bold, TextAnchor.MiddleLeft);
            _taskLine.color = new Color(0.9f, 0.93f, 0.95f);
            ProtoUi.Anchor(_taskLine.rectTransform, 0f, 1f, 0f, 1f, 30f, -110f, 1000f, -76f);

            _toast = ProtoUi.Label(transform, 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            _toast.color = new Color(0.5f, 0.9f, 0.6f);
            ProtoUi.Anchor(_toast.rectTransform, 0.2f, 0f, 0.8f, 0f, 0f, 120f, 0f, 160f);

            // Telefon: sol altta dik bir ekran (sağ taraf mini oyun panellerinin yeri).
            _phone = ProtoUi.Panel(transform, "Telefon", new Color(0.05f, 0.06f, 0.08f, 0.95f));
            var rt = (RectTransform)_phone.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(400f, 560f);
            rt.anchoredPosition = new Vector2(30f, 30f);
            GameObject screen = ProtoUi.Panel(_phone.transform, "Ekran", new Color(0.09f, 0.12f, 0.15f, 1f));
            ProtoUi.Anchor((RectTransform)screen.transform, 0f, 0f, 1f, 1f, 12f, 40f, -12f, -14f);
            Text header = ProtoUi.Label(screen.transform, 19, FontStyle.Normal, TextAnchor.MiddleLeft);
            header.text = "<b>Dayı</b>  <color=#90a4ae>· çevrimiçi</color>";
            ProtoUi.Anchor(header.rectTransform, 0f, 1f, 1f, 1f, 16f, -44f, -16f, -10f);

            // Mesajlar WhatsApp gibi alttan dizilir: en yeni hep görünür, sığmayan eskiler yukarıda maskeyle gizlenir.
            var messages = new GameObject("Mesajlar", typeof(RectTransform));
            messages.transform.SetParent(screen.transform, false);
            ProtoUi.Anchor((RectTransform)messages.transform, 0f, 0f, 1f, 1f, 0f, 0f, 0f, -48f);
            messages.AddComponent<RectMask2D>();
            _phoneText = ProtoUi.Label(messages.transform, 19, FontStyle.Normal, TextAnchor.LowerLeft);
            _phoneText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _phoneText.verticalOverflow = VerticalWrapMode.Overflow;
            ProtoUi.Anchor(_phoneText.rectTransform, 0f, 0f, 1f, 1f, 16f, 12f, -16f, -4f);
            Text hint = ProtoUi.Label(_phone.transform, 15, FontStyle.Normal, TextAnchor.MiddleCenter);
            hint.text = "[T] kapat";
            hint.color = new Color(0.6f, 0.65f, 0.7f);
            ProtoUi.Anchor(hint.rectTransform, 0f, 0f, 1f, 0f, 0f, 8f, 0f, 36f);
        }
    }
}
