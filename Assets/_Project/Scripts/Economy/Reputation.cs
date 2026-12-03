// ============================================================================
// Almost Original: Fake & Flip Simulator · Reputation.cs
// Mekanik: Şüphe ve ün sistemi: sahte satınca şüphe artar, dürüst satış ün kazandırır; şüphe
//          yükselince denetim olayı ve rapor.
// Neden:   Sahtecilik oyununun risk-ödül dengesi: çok kazandıran sahte, yakalanma riskini de
//          büyütür.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Economy
{
    /// <summary>
    /// Şüphe ve ün v0 (prototip) + denetim olayı.
    /// Şüphe (0-100): sahte satınca artar (kötü sahte daha çok), çakma orijinale ne kadar benzerse o kadar artar,
    /// sahte parçalı tamiri "tamirli" diye satmak da biraz artırır. Zamanla yavaşça düşer.
    /// Ün (0-100): dürüst satış (sağlam, tamirli) artırır; sahte çıkan ürün için alıcı şikâyeti ve denetimde yakalanmak düşürür.
    /// Şüphe eşiği geçince uyarı gelir, bir süre sonra denetim: atölyedeki bütün mallara bakılır,
    /// sahteler (ve orijinale çok benzeyen çakmalar) toplanır, ceza kesilir. Temiz çıkarsan ün artar, şüphe düşer.
    /// Kare başına iş: sadece sayaç kontrolü; HUD yazısı değer değişince güncellenir.
    /// </summary>
    public sealed class Reputation : MonoBehaviour
    {
        [Header("Şüphe")]
        [SerializeField] private float suspicionDecayPerMinute = 3f;
        [SerializeField] private float inspectionThreshold = 60f;
        [Tooltip("Uyarıdan denetime kadar geçen süre (saniye, prototip için kısa).")]
        [SerializeField] private Vector2 inspectionDelaySec = new Vector2(45f, 75f);
        [Tooltip("Bu benzerliğin üstündeki çakmalar denetimde 'taklit' sayılır.")]
        [Range(0f, 1f)] [SerializeField] private float knockoffViolationSimilarity = 0.75f;

        [Header("Ceza")]
        [Tooltip("Yakalanan her sahte için ceza: orijinal satış fiyatının bu oranı.")]
        [SerializeField] private float finePerItemRatio = 0.2f;
        [SerializeField] private int minFinePerItem = 500;

        [Header("Şikâyet")]
        [Tooltip("Sahte satınca alıcının sonradan fark edip şikâyet etmesi: kötü sahtede bu orana kadar.")]
        [Range(0f, 1f)] [SerializeField] private float maxComplaintChance = 0.6f;
        [SerializeField] private Vector2 complaintDelaySec = new Vector2(20f, 40f);

        private const float Max = 100f;

        private float _suspicion;
        private float _reputation = 50f;
        private bool _inspectionScheduled;
        private float _inspectionAt;
        private readonly List<float> _complaintsAt = new List<float>(4);
        private readonly List<ProductInstance> _seized = new List<ProductInstance>(8);

        private Wallet _wallet;
        private FirstPersonController _player;
        private Text _hud;
        private int _shownSuspicion = -1, _shownReputation = -1;
        private Text _toast;
        private float _toastUntil;
        private GameObject _report;
        private Text _reportText;

        public float Suspicion => _suspicion;
        public float Fame => _reputation;

        private void Awake()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            _player = FindAnyObjectByType<FirstPersonController>();
            EnsureUiInput();
            BuildUi();
            _report.SetActive(false);
            _toast.enabled = false;
            RefreshHud();
        }

        // ---------------- Olaylar (diğer sistemler çağırır) ----------------

        /// <summary>Bir ürün satıldı (online ilan). Ürün yok edilmeden önce çağrılmalı.</summary>
        public void OnSold(ProductInstance product)
        {
            if (product == null) return;
            if (product.MadeByPlayer)
            {
                // Çakma: farklı isim ama orijinale çok benzerse marka taklidi riski.
                AddSuspicion(product.FakeQuality * 10f);
                return;
            }
            if (product.Condition == ProductCondition.Sahte)
            {
                // Sahteyi (bilerek ya da bilmeden) sattın: kötü sahte daha çok dikkat çeker, alıcı fark edebilir.
                float crude = 1f - product.FakeQuality;
                AddSuspicion(6f + crude * 20f);
                if (Random.value < crude * maxComplaintChance)
                    _complaintsAt.Add(Time.time + Random.Range(complaintDelaySec.x, complaintDelaySec.y));
                return;
            }
            if (product.Condition == ProductCondition.Tamirli && product.HasFakeParts)
            {
                AddSuspicion(4f);
                return;
            }
            // Dürüst satış.
            AddFame(product.Condition == ProductCondition.Tamirli ? 3f : 2f);
            AddSuspicion(-1f);
        }

        public void AddSuspicion(float amount)
        {
            _suspicion = Mathf.Clamp(_suspicion + amount, 0f, Max);
            if (!_inspectionScheduled && _suspicion >= inspectionThreshold)
            {
                _inspectionScheduled = true;
                _inspectionAt = Time.time + Random.Range(inspectionDelaySec.x, inspectionDelaySec.y);
                ShowToast("Mahallede söylentiler var... Yakında DENETİM gelebilir! Sahteleri elden çıkar.", 6f);
            }
            RefreshHud();
        }

        public void AddFame(float amount)
        {
            _reputation = Mathf.Clamp(_reputation + amount, 0f, Max);
            RefreshHud();
        }

        // ---------------- Zaman ----------------

        private void Update()
        {
            float now = Time.time;
            if (_suspicion > 0f && !_inspectionScheduled)
            {
                _suspicion = Mathf.Max(0f, _suspicion - suspicionDecayPerMinute / 60f * Time.deltaTime);
                RefreshHud();
            }
            for (int i = _complaintsAt.Count - 1; i >= 0; i--)
            {
                if (now < _complaintsAt[i]) continue;
                _complaintsAt.RemoveAt(i);
                AddFame(-10f);
                AddSuspicion(10f);
                ShowToast("Bir alıcı şikâyet etti: \"Aldığım ürün sahte çıktı!\"  Ün düştü, şüphe arttı.", 5f);
            }
            if (_inspectionScheduled && now >= _inspectionAt)
            {
                // Bir ekran açıkken (tamir, ilan, envanter) baskın yapma; kapanınca gelsin.
                if (_report.activeSelf || (_player != null && _player.InputLocked)) _inspectionAt = now + 3f;
                else RunInspection();
            }
            if (_toast.enabled && now >= _toastUntil) _toast.enabled = false;
        }

        // ---------------- Denetim ----------------

        // O(ürün sayısı), ~20; sadece denetim anında.
        private void RunInspection()
        {
            _inspectionScheduled = false;
            _seized.Clear();
            int fine = 0;
            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                ProductInstance p = all[i];
                if (p == null || p.Data == null) continue;
                if (p.TryGetComponent(out ForSaleTag sale) && sale.Active) continue; // Satıcının malı.
                bool violation = p.Condition == ProductCondition.Sahte &&
                                 (!p.MadeByPlayer || p.FakeQuality >= knockoffViolationSimilarity);
                if (!violation) continue;
                _seized.Add(p);
                fine += Mathf.Max(minFinePerItem, Mathf.RoundToInt(p.Data.SellOriginal.min * finePerItemRatio / 10f) * 10);
            }

            string text;
            if (_seized.Count == 0)
            {
                AddFame(10f);
                _suspicion = Mathf.Max(0f, _suspicion - 30f);
                text = "<b>DENETİM</b>\n\nMemurlar atölyeyi baştan sona aradı.\n\n<color=#66bb6a>Temiz çıktın!</color>\nŞüphe azaldı, ünün arttı.";
            }
            else
            {
                int paid = Mathf.Min(fine, _wallet != null ? _wallet.Balance : 0);
                if (paid > 0) _wallet.TrySpend(paid);
                var names = new System.Text.StringBuilder(128);
                for (int i = 0; i < _seized.Count; i++)
                {
                    names.Append("  • ").Append(_seized[i].DisplayName).Append('\n');
                    if (_seized[i].IsHeld) _seized[i].GetComponent<AlmostOriginal.Interaction.Pickup>().Drop();
                    Destroy(_seized[i].gameObject);
                }
                AddFame(-15f);
                _suspicion = 30f;
                text = "<b>DENETİM</b>\n\nMemurlar atölyede <color=#ff8a65>" + _seized.Count + " sahte ürün</color> buldu ve el koydu:\n" +
                       names + "\nCeza: <color=#ff8a65>" + MoneyFormat.Format(fine) + "</color>" +
                       (paid < fine ? "  (paran yetmedi, " + MoneyFormat.Format(paid) + " ödendi)" : "") +
                       "\nÜnün düştü.";
            }
            Debug.Log("[Denetim] " + (_seized.Count == 0 ? "temiz" : _seized.Count + " sahte, ceza " + fine));
            RefreshHud();
            ShowReport(text);
        }

        private void ShowReport(string text)
        {
            _reportText.text = text;
            _report.SetActive(true);
            if (_player != null) _player.InputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void CloseReport()
        {
            _report.SetActive(false);
            if (_player != null) _player.InputLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // ---------------- Arayüz ----------------

        // Yazı sadece tam sayı değer değişince yeniden kurulur (karede tahsis yok).
        private void RefreshHud()
        {
            if (_hud == null) return;
            int s = Mathf.RoundToInt(_suspicion), r = Mathf.RoundToInt(_reputation);
            if (s == _shownSuspicion && r == _shownReputation) return;
            _shownSuspicion = s;
            _shownReputation = r;
            string color = s >= inspectionThreshold ? "#ff5252" : s >= 30 ? "#ffd54f" : "#cfd8dc";
            _hud.text = "<color=" + color + ">Şüphe %" + s + "</color>   ·   Ün %" + r;
        }

        private void ShowToast(string text, float seconds)
        {
            _toast.text = text;
            _toast.enabled = true;
            _toastUntil = Time.time + seconds;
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
            // Para göstergesinin altında (sağ üst).
            _hud = ProtoUi.Label(transform, 22, FontStyle.Bold, TextAnchor.MiddleRight);
            ProtoUi.Anchor(_hud.rectTransform, 1f, 1f, 1f, 1f, -520f, -110f, -30f, -74f);

            _toast = ProtoUi.Label(transform, 22, FontStyle.Bold, TextAnchor.MiddleCenter);
            _toast.color = new Color(1f, 0.6f, 0.45f);
            ProtoUi.Anchor(_toast.rectTransform, 0.15f, 1f, 0.85f, 1f, 0f, -140f, 0f, -100f);

            _report = ProtoUi.Panel(transform, "DenetimRaporu", new Color(0.07f, 0.08f, 0.1f, 0.96f));
            var rt = (RectTransform)_report.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(620f, 460f);
            _reportText = ProtoUi.Label(_report.transform, 21, FontStyle.Normal, TextAnchor.UpperLeft);
            ProtoUi.Anchor(_reportText.rectTransform, 0f, 0f, 1f, 1f, 28f, 80f, -28f, -24f);
            Button ok = ProtoUi.Button(_report.transform, "Tamam", new Color(0.3f, 0.35f, 0.45f), CloseReport);
            ProtoUi.Anchor((RectTransform)ok.transform, 0.35f, 0f, 0.65f, 0f, 0f, 20f, 0f, 64f);
        }
    }
}
