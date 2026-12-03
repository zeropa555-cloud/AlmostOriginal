// ============================================================================
// Almost Original: Fake & Flip Simulator · InventoryPanel.cs
// Mekanik: Tab ile açılan envanter: depodaki, atölyedeki ve eldeki ürünler, hâlleri ve tahmini
//          değerleri.
// Neden:   Elindeki malı ve değerini bir bakışta görüp ne satacağına karar vermek için.
// ============================================================================

using System.Collections.Generic;
using System.Text;
using AlmostOriginal.Economy;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AlmostOriginal.Inventory
{
    /// <summary>
    /// Tab ile açılan envanter listesi: depodaki (raflardaki), atölyede duran ve eldeki ürünler,
    /// hâlleri ve tahmini değerleri. Açıkken etrafa bakma kilitlenir.
    /// Liste sadece açılırken (ve açıkken saniyede 2 kez) yeniden yazılır; kapalıyken maliyet yok.
    /// </summary>
    public sealed class InventoryPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text bodyText;
        [SerializeField] private Text summaryText;
        [SerializeField] private float refreshIntervalSec = 0.5f;

        private readonly StringBuilder _sb = new StringBuilder(1024);
        private readonly List<ProductInstance> _stored = new List<ProductInstance>(32);
        private readonly List<ProductInstance> _loose = new List<ProductInstance>(32);
        private readonly List<PartStock.Entry> _parts = new List<PartStock.Entry>(32);
        private ProductInstance _held;
        private FirstPersonController _player;
        private float _nextRefresh;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void Awake()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            if (panelRoot == null || bodyText == null)
            {
                Debug.LogError("[InventoryPanel] panelRoot veya bodyText atanmadı.", this);
                enabled = false;
                return;
            }
            panelRoot.SetActive(false);
            // Ürün çoğalınca liste panele sığsın: yazı otomatik küçülür (alttaki satırlar kesilmesin).
            bodyText.resizeTextForBestFit = true;
            bodyText.resizeTextMinSize = 12;
            bodyText.resizeTextMaxSize = bodyText.fontSize;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) SetOpen(!IsOpen);
            if (IsOpen && Time.unscaledTime >= _nextRefresh) Refresh();
        }

        public void SetOpen(bool open)
        {
            panelRoot.SetActive(open);
            if (_player != null) _player.InputLocked = open;
            if (open) Refresh();
        }

        private void OnDisable()
        {
            if (_player != null && IsOpen) _player.InputLocked = false;
        }

        // O(ürün × depo alanı); ~20 × 2. Sadece panel açıkken.
        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + refreshIntervalSec;
            _stored.Clear();
            _loose.Clear();
            _held = null;

            IReadOnlyList<ProductInstance> all = ProductRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                ProductInstance p = all[i];
                if (p == null || p.Data == null) continue;
                if (p.TryGetComponent(out ForSaleTag sale) && sale.Active) continue; // Satıcının malı, senin değil.
                if (p.IsHeld) _held = p;
                else if (StorageZone.Find(p.transform.position) != null) _stored.Add(p);
                else _loose.Add(p);
            }

            _sb.Clear();
            int storedValue = AppendGroup("DEPODA (raflarda)", _stored);
            int looseValue = AppendGroup("ATÖLYEDE (raf dışında)", _loose);
            int heldValue = 0;
            if (_held != null)
            {
                _sb.Append("<b>ELİNDE</b>\n");
                heldValue = AppendLine(_held);
            }
            AppendParts();
            bodyText.text = _sb.ToString();

            if (summaryText != null)
            {
                int count = _stored.Count + _loose.Count + (_held != null ? 1 : 0);
                summaryText.text = count + " ürün  ·  Tahmini toplam değer: " +
                                   FormatMoney(storedValue + looseValue + heldValue) + "     [Tab] Kapat";
            }
        }

        // Parça stoğu: "Kayısı Fon 18 Pro · Batarya ×2" (sahte parçalar mor).
        private void AppendParts()
        {
            PartStock.CopyTo(_parts);
            _sb.Append("\n<b>PARÇALAR</b>  (").Append(_parts.Count).Append(")\n");
            if (_parts.Count == 0)
            {
                _sb.Append("   —\n");
                return;
            }
            for (int i = 0; i < _parts.Count; i++)
            {
                PartStock.Entry e = _parts[i];
                _sb.Append("   ").Append(e.Product != null ? e.Product.DisplayName : "?").Append("  ·  ");
                if (e.Fake) _sb.Append("<color=#ce93d8>").Append(e.PartName).Append(" (sahte)</color>");
                else _sb.Append(e.PartName);
                _sb.Append("  ×").Append(e.Count).Append('\n');
            }
        }

        private int AppendGroup(string title, List<ProductInstance> items)
        {
            _sb.Append("<b>").Append(title).Append("</b>  (").Append(items.Count).Append(")\n");
            if (items.Count == 0)
            {
                _sb.Append("   —\n\n");
                return 0;
            }
            int total = 0;
            for (int i = 0; i < items.Count; i++) total += AppendLine(items[i]);
            _sb.Append('\n');
            return total;
        }

        private int AppendLine(ProductInstance p)
        {
            int value = p.EstimatedValue();
            _sb.Append("   ").Append(p.DisplayName)
                .Append("  ·  <color=").Append(ConditionColor(p.ShownCondition)).Append('>')
                .Append(p.ConditionLabel()).Append("</color>")
                .Append("  ·  ~").Append(FormatMoney(value)).Append('\n');
            return value;
        }

        private static string ConditionColor(ProductCondition c)
        {
            switch (c)
            {
                case ProductCondition.Bozuk: return "#ff8a65";
                case ProductCondition.Saglam: return "#66bb6a";
                case ProductCondition.Tamirli: return "#aed581";
                case ProductCondition.Sahte: return "#ffd54f";
                case ProductCondition.Hurda: return "#90a4ae";
                default: return "#b0bec5";
            }
        }

        private static string FormatMoney(int amount) => MoneyFormat.Format(amount);
    }
}
