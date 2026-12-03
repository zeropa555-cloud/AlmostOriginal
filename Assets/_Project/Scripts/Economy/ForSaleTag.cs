// ============================================================================
// Almost Original: Fake & Flip Simulator · ForSaleTag.cs
// Mekanik: Satıcıdaki ürünün fiyat etiketi: almadan önce ödeme; para yetmiyorsa alınamaz.
// Neden:   Satın almayı genel etkileşim sistemine bağımlılık eklemeden 'kapı' olarak eklemek için.
// ============================================================================

using AlmostOriginal.Day;
using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using UnityEngine;

namespace AlmostOriginal.Economy
{
    /// <summary>
    /// Satıcının tezgâhındaki ürün: almadan önce fiyatı ödenir.
    /// Paran yetmiyorsa yazı "Paran yetmiyor" olur ve ürün alınamaz.
    /// Yazılar sadece kurulurken ve para değişince oluşturulur (karede tahsis yok).
    /// </summary>
    [RequireComponent(typeof(Pickup))]
    public sealed class ForSaleTag : MonoBehaviour, IPurchaseGate
    {
        [SerializeField] private int price;

        private Wallet _wallet;
        private bool _active;
        private string _buyPrompt = "";
        private string _poorPrompt = "";

        public int Price => price;
        public bool Active => _active;

        public string Prompt => _wallet != null && !_wallet.CanAfford(price) ? _poorPrompt : _buyPrompt;

        /// <summary>Satıcı ürünü tezgâha koyarken çağırır.</summary>
        public void Setup(int newPrice, Wallet wallet)
        {
            price = Mathf.Max(0, newPrice);
            _wallet = wallet;
            _active = true;
            RefreshPrompt();
            GetComponent<Pickup>().SetPurchaseGate(this);
        }

        /// <summary>Yoklamadan sonra fiyat değişir (doğru "sahte" → ucuzlar, yanlış "sahte" → satıcı alınır, pahalanır).</summary>
        public void SetPrice(int newPrice)
        {
            price = Mathf.Max(0, newPrice);
            RefreshPrompt();
        }

        /// <summary>Ürünün yazısı değişince (ör. yoklandı) satın alma yazısını yeniden kurar.</summary>
        public void RefreshPrompt()
        {
            var product = GetComponent<ProductInstance>();
            string name = product != null && product.Data != null
                ? product.DisplayName + " (" + product.ConditionLabel() + ")"
                : gameObject.name;
            string priceText = MoneyFormat.Format(price);
            _buyPrompt = "[E]  Satın al: " + name + "   —   " + priceText;
            _poorPrompt = "Paran yetmiyor: " + name + "   —   " + priceText;
        }

        public bool TryPurchase(Interactor buyer)
        {
            if (!_active) return true;
            if (_wallet == null || !_wallet.TrySpend(price)) return false;
            _active = false; // Artık senin; normal eşya gibi davranır.
            DayStats.Record(DayStats.Kind.SatinAlindi);
            var product = GetComponent<ProductInstance>();
            if (product != null && product.Verdict == AuthenticityVerdict.Sahte) DayStats.Record(DayStats.Kind.SahteAlindi);
            transform.SetParent(null, true); // Satıcının altından çıkar.
            return true;
        }
    }
}
