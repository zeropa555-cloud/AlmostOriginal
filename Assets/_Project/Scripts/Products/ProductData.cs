// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductData.cs
// Mekanik: Bir ürün tipinin sabit bilgileri (ScriptableObject): ad, kategori, fiyat aralığı,
//          parçalar, kumaş/deri mi.
// Neden:   Ürünleri tablodan veri olarak üretmek; yeni ürün = yeni veri dosyası.
// ============================================================================

using System;
using UnityEngine;

namespace AlmostOriginal.Products
{
    public enum ProductCategory
    {
        Elektronik,
        Giyim,
        EvEsyasi,
    }

    /// <summary>Ürünün hangi mini oyunlara girebildiği.</summary>
    [Flags]
    public enum ProductMinigames
    {
        None = 0,
        Tamir = 1 << 0,
        Sahte = 1 << 1,
        Sokum = 1 << 2,
    }

    /// <summary>Oyunda bir ürünün o anki hâli.</summary>
    public enum ProductCondition
    {
        // Sayılar sabit: prefab'lar ve kayıtlar bu sayıları saklar, sırayı değiştirme.
        Bozuk = 0,
        Tamirli = 1,
        Sahte = 2,
        Parcalanmis = 3,
        Saglam = 4,
        Hurda = 5, // Tamir edilemez; sadece sökülüp parçası kullanılır.
    }

    /// <summary>Fiyat aralığı (₺). Gerçek fiyat pazarlıkta bu aralıktan seçilir.</summary>
    [Serializable]
    public struct PriceRange
    {
        public int min;
        public int max;

        public PriceRange(int min, int max)
        {
            this.min = min;
            this.max = max;
        }

        public bool IsValid => max >= min && min >= 0;
        public int Middle => (min + max) / 2;
    }

    /// <summary>Ürünün bir parçası. Söküm mini oyununda parça stoğuna düşer.</summary>
    [Serializable]
    public struct ProductPart
    {
        public string name;
        [Tooltip("Parçanın orijinal değeri (₺).")]
        public int value;
    }

    /// <summary>
    /// Bir ürün tipinin sabit bilgileri (Ürünler sekmesindeki bir satır).
    /// Sahnedeki tek tek eşyalar bunu ProductInstance ile kullanır; değerleri buradan değiştirirsin.
    /// </summary>
    [CreateAssetMenu(menuName = "Almost Original/Ürün", fileName = "URN_Yeni")]
    public sealed class ProductData : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kalıcı kimlik; kayıt sistemi bunu kullanır, sonradan değiştirme.")]
        [SerializeField] private string id = "";
        [SerializeField] private string displayName = "Ürün";
        [SerializeField] private string productType = "";
        [SerializeField] private ProductCategory category;

        [Header("Hâl ve parçalar")]
        [SerializeField] private string brokenDescription = "";
        [SerializeField] private ProductPart[] parts = Array.Empty<ProductPart>();

        [Header("Fiyatlar (₺)")]
        [SerializeField] private PriceRange buyBroken;
        [SerializeField] private PriceRange sellOriginal;
        [SerializeField] private bool canBeFaked = true;
        [SerializeField] private int fakeCost;
        [SerializeField] private PriceRange sellFake;

        [Header("Sahte yapma")]
        [Tooltip("Sahteyi ele veren detaylar (sahte yapma mini oyununda kontrol edilir).")]
        [SerializeField] private string[] fakeTells = Array.Empty<string>();

        [Header("Oyun")]
        [SerializeField] private ProductMinigames minigames = ProductMinigames.Tamir;
        [SerializeField] private bool inPlaytest = true;
        [SerializeField] private GameObject prefab;
        [SerializeField] private Sprite icon;

        public string Id => id;
        public string DisplayName => displayName;
        public string ProductType => productType;

        /// <summary>
        /// Kumaş/deri ürün mü? Bunlar sökülerek değil yama ile tamir edilir (yırtığı bul, yamala).
        /// Giyim kategorisinde saat gibi mekanik ürünler hariç (onlar elektronik gibi sökülür).
        /// </summary>
        public bool IsTextile => category == ProductCategory.Giyim &&
                                 productType.IndexOf("saat", StringComparison.OrdinalIgnoreCase) < 0;
        public ProductCategory Category => category;
        public string BrokenDescription => brokenDescription;
        public ProductPart[] Parts => parts;
        public PriceRange BuyBroken => buyBroken;
        public PriceRange SellOriginal => sellOriginal;
        public bool CanBeFaked => canBeFaked;
        public int FakeCost => fakeCost;
        public PriceRange SellFake => sellFake;
        public string[] FakeTells => fakeTells;
        public ProductMinigames Minigames => minigames;
        public bool InPlaytest => inPlaytest;
        public GameObject Prefab => prefab;
        public Sprite Icon => icon;

        public bool Supports(ProductMinigames game) => (minigames & game) == game;

#if UNITY_EDITOR
        /// <summary>Sadece editör aracı ilk oluştururken kullanır.</summary>
        public void EditorInitialize(string newId, string newName, string type, ProductCategory newCategory,
            string broken, ProductPart[] newParts, PriceRange buy, PriceRange sell, bool fakeable,
            int newFakeCost, PriceRange fakeSell, string[] tells, ProductMinigames games, bool playtest)
        {
            id = newId;
            displayName = newName;
            productType = type;
            category = newCategory;
            brokenDescription = broken;
            parts = newParts;
            buyBroken = buy;
            sellOriginal = sell;
            canBeFaked = fakeable;
            fakeCost = newFakeCost;
            sellFake = fakeSell;
            fakeTells = tells;
            minigames = games;
            inPlaytest = playtest;
        }

        public void EditorSetPrefab(GameObject newPrefab) => prefab = newPrefab;

        private void OnValidate()
        {
            if (!buyBroken.IsValid || !sellOriginal.IsValid || (canBeFaked && !sellFake.IsValid))
            {
                Debug.LogWarning($"[ProductData] {name}: fiyat aralığında min > max ya da eksi değer var.", this);
            }
            if (canBeFaked && !Supports(ProductMinigames.Sahte))
            {
                Debug.LogWarning($"[ProductData] {name}: sahtesi yapılabilir ama 'Sahte' mini oyunu işaretli değil.", this);
            }
        }
#endif
    }
}
