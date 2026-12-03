// ============================================================================
// Almost Original: Fake & Flip Simulator · VendorStall.cs
// Mekanik: Satıcı tezgâhı: gün başında her boş noktaya stoktan rastgele ürün koyar ve fiyat
//          etiketler.
// Neden:   Oyuncunun ucuz/bozuk mal bulup alabileceği bir kaynak; ileride bit pazarı satıcıları da
//          bunu kullanacak.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Products;
using UnityEngine;

namespace AlmostOriginal.Economy
{
    /// <summary>
    /// Satıcı tezgâhı: oyun başlarken her boş noktaya stok listesinden rastgele bir ürün koyar ve fiyat etiketler.
    /// Şimdilik sabit fiyat; pazarlık 5. haftada gelecek. İleride bit pazarındaki satıcılar da bunu kullanacak.
    /// Restock: O(nokta sayısı), sadece gün başında çağrılır.
    /// </summary>
    public sealed class VendorStall : MonoBehaviour
    {
        [SerializeField] private ProductData[] stock;
        [SerializeField] private Transform[] spawnPoints;
        [Tooltip("Satıcı, ürünün tahmini değerinin üstüne bu kadar kâr koyar.")]
        [SerializeField] private float markup = 1.15f;
        [SerializeField] private int roundTo = 50;

        private readonly List<ForSaleTag> _onDisplay = new List<ForSaleTag>(8);
        private Wallet _wallet;

        private void Start()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            if (_wallet == null) Debug.LogError("[VendorStall] Wallet bulunamadı; ürünler satılamaz.", this);
            Restock();
        }

        /// <summary>Yeni gün: tezgâhta satılmadan kalanlar kalkar, tamamen yeni mal gelir.</summary>
        public void NewDay()
        {
            for (int i = 0; i < _onDisplay.Count; i++)
            {
                if (_onDisplay[i] != null && _onDisplay[i].Active) Destroy(_onDisplay[i].gameObject);
            }
            _onDisplay.Clear();
            Restock();
        }

        /// <summary>Satılmış ya da kaybolmuş ürünlerin yerine yenilerini koyar.</summary>
        public void Restock()
        {
            if (stock == null || stock.Length == 0 || spawnPoints == null) return;

            // Hâlâ satışta olanlar yerinde kalır; satılmış olanlar listeden düşer.
            for (int i = _onDisplay.Count - 1; i >= 0; i--)
            {
                if (_onDisplay[i] == null || !_onDisplay[i].Active) _onDisplay.RemoveAt(i);
            }

            for (int i = _onDisplay.Count; i < spawnPoints.Length; i++)
            {
                Transform point = spawnPoints[i];
                ProductData data = PickRandom();
                if (point == null || data == null) continue;

                GameObject item = Instantiate(data.Prefab, point.position, point.rotation, transform);
                item.name = data.DisplayName + " (satışta)";
                var tag = item.GetComponent<ForSaleTag>();
                if (tag == null) tag = item.AddComponent<ForSaleTag>();
                var product = item.GetComponent<ProductInstance>();
                tag.Setup(PriceFor(product), _wallet);
                _onDisplay.Add(tag);
            }
        }

        // Aynı ürün tezgâhta iki kez olmasın diye önce tezgâhtakilerden farklı olanı dener. O(deneme × tezgâh), ~8 × 4.
        private ProductData PickRandom()
        {
            ProductData fallback = null;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                ProductData candidate = stock[Random.Range(0, stock.Length)];
                if (candidate == null || candidate.Prefab == null) continue;
                fallback = candidate;
                if (!IsOnDisplay(candidate)) return candidate;
            }
            if (fallback == null) Debug.LogWarning("[VendorStall] Stokta prefab'ı olan ürün bulunamadı.", this);
            return fallback;
        }

        private bool IsOnDisplay(ProductData data)
        {
            for (int i = 0; i < _onDisplay.Count; i++)
            {
                if (_onDisplay[i] == null) continue;
                var product = _onDisplay[i].GetComponent<ProductInstance>();
                if (product != null && product.Data == data) return true;
            }
            return false;
        }

        /// <summary>
        /// Öğretici: tezgâhta etiketinde "sahte" yazan bir ürün olsun (zaten varsa dokunmaz).
        /// Sahtesi yapılabilen, yoklanmamış ürünlerden sonuncusu seçilir ki diğerleri "belirsiz" kalsın. O(tezgâh), ~4.
        /// </summary>
        public bool PlaceTutorialFake()
        {
            ForSaleTag pick = null;
            for (int i = 0; i < _onDisplay.Count; i++)
            {
                ForSaleTag tag = _onDisplay[i];
                if (tag == null || !tag.Active) continue;
                var product = tag.GetComponent<ProductInstance>();
                if (product == null) continue;
                if (product.IsFake && product.Verdict == AuthenticityVerdict.Sahte) return true; // Zaten var.
                if (product.NeedsInspection) pick = tag;
            }
            if (pick == null) return false;
            var fake = pick.GetComponent<ProductInstance>();
            fake.MakeTutorialFake();
            pick.SetPrice(PriceFor(fake));
            pick.gameObject.name = fake.DisplayName + " (satışta, sahte)";
            return true;
        }

        private int PriceFor(ProductInstance product)
        {
            int baseValue = product != null ? product.EstimatedValue() : 0;
            int raw = Mathf.RoundToInt(baseValue * markup);
            int step = Mathf.Max(1, roundTo);
            return Mathf.Max(step, Mathf.RoundToInt(raw / (float)step) * step);
        }
    }
}
