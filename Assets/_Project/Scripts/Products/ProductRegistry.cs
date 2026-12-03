// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductRegistry.cs
// Mekanik: Sahnedeki tüm ürünlerin listesi; ürünler açılınca kendini ekler, kapanınca çıkarır.
// Neden:   Envanter, müşteri ve gün sonu gibi sistemlerin ürünleri aramadan bulması için.
// ============================================================================

using System.Collections.Generic;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Sahnedeki bütün ürün eşyalarının listesi. Ürünler açılınca kendini ekler, kapanınca çıkarır.
    /// Dışarıya sadece okuma açık; listeyi sadece ProductInstance değiştirir.
    /// Ekle/çıkar: O(N), N = sahnedeki ürün sayısı (playtest'te ~20); sık çağrılmaz.
    /// </summary>
    public static class ProductRegistry
    {
        private static readonly List<ProductInstance> Products = new List<ProductInstance>(64);

        public static IReadOnlyList<ProductInstance> All => Products;

        /// <summary>Yeni bir ürün sahneye girince (ör. satıcı yeni ürün koyunca) yayınlanır.</summary>
        public static event System.Action<ProductInstance> Registered;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Products.Clear();
            Registered = null;
        } // "Domain reload" kapalıysa eski oyundan kalanları temizle.

        /// <summary>Ana menüden yeni oyun (sahne yeniden yüklenmeden önce).</summary>
        public static void ResetForNewGame() => ResetOnPlay();

        internal static void Register(ProductInstance product)
        {
            if (product == null || Products.Contains(product)) return;
            Products.Add(product);
            Registered?.Invoke(product);
        }

        internal static void Unregister(ProductInstance product)
        {
            Products.Remove(product);
        }
    }
}
