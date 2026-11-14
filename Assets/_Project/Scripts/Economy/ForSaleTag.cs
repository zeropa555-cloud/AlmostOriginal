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

            var product = GetComponent<ProductInstance>();
            string name = product != null && product.Data != null
                ? product.Data.DisplayName + " (" + product.ConditionLabel() + ")"
                : gameObject.name;
            string priceText = MoneyFormat.Format(price);
            _buyPrompt = "[E]  Satın al: " + name + "   —   " + priceText;
            _poorPrompt = "Paran yetmiyor: " + name + "   —   " + priceText;

            GetComponent<Pickup>().SetPurchaseGate(this);
        }

        public bool TryPurchase(Interactor buyer)
        {
            if (!_active) return true;
            if (_wallet == null || !_wallet.TrySpend(price)) return false;
            _active = false; // Artık senin; normal eşya gibi davranır.
            transform.SetParent(null, true); // Satıcının altından çıkar.
            return true;
        }
    }
}
