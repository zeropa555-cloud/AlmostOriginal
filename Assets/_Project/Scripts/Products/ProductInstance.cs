using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Sahnedeki tek bir ürün eşyası: hangi ürün olduğu (ProductData), şu anki hâli ve hasarı.
    /// Oyun başlarken hâli mantıklı bir rastgelelikle seçilir (çoğu bozuk, bazısı sağlam, nadiren sahte).
    /// Hâl değişince "[E] Al: ..." yazısını da günceller.
    /// </summary>
    [RequireComponent(typeof(Pickup))]
    public sealed class ProductInstance : MonoBehaviour
    {
        [SerializeField] private ProductData data;
        [SerializeField] private ProductCondition condition = ProductCondition.Bozuk;
        [Tooltip("0 = hiç hasar yok, 1 = tamamen hurda. Sadece bozuk ürünlerde anlamlı.")]
        [Range(0f, 1f)] [SerializeField] private float damage = 0.5f;

        [Header("Başlangıçta rastgele hâl")]
        [Tooltip("Açıksa oyun başlarken hâl ve hasar rastgele seçilir; kapalıysa yukarıdaki değerler kullanılır.")]
        [SerializeField] private bool randomizeOnStart = true;
        [Range(0f, 1f)] [SerializeField] private float chanceWorking = 0.25f;
        [Tooltip("Önceki sahibi farkında olmadan sahte satmış olabilir (sadece sahtesi yapılabilen ürünlerde).")]
        [Range(0f, 1f)] [SerializeField] private float chanceFake = 0.1f;
        [SerializeField] private Vector2 damageRange = new Vector2(0.2f, 0.9f);

        private Pickup _pickup;

        public ProductData Data => data;
        public ProductCondition Condition => condition;
        public float Damage => damage;
        public bool IsFake => condition == ProductCondition.Sahte;
        public bool IsHeld => _pickup != null && _pickup.IsHeld;

        private void Awake()
        {
            _pickup = GetComponent<Pickup>();
            if (data == null)
            {
                Debug.LogError("[ProductInstance] ProductData atanmadı.", this);
                return;
            }
            if (randomizeOnStart) RollStartingCondition();
            RefreshLabel();
        }

        private void OnEnable() => ProductRegistry.Register(this);

        private void OnDisable() => ProductRegistry.Unregister(this);

        // Mantık: ikinci el ürünlerin çoğu bozuktur; bazıları çalışır; az bir kısmı sahte çıkar.
        private void RollStartingCondition()
        {
            float roll = Random.value;
            if (data.CanBeFaked && roll < chanceFake)
            {
                condition = ProductCondition.Sahte;
            }
            else if (roll < chanceFake + chanceWorking)
            {
                condition = ProductCondition.Saglam;
            }
            else
            {
                condition = ProductCondition.Bozuk;
                damage = Random.Range(damageRange.x, damageRange.y);
            }
        }

        public void SetCondition(ProductCondition newCondition)
        {
            if (condition == newCondition) return;
            condition = newCondition;
            if (newCondition != ProductCondition.Bozuk) damage = 0f;
            RefreshLabel();
        }

        /// <summary>Hâle göre şu anki tahmini değer (TL). Ekonomi dengesinde ince ayar yapılacak.</summary>
        public int EstimatedValue()
        {
            if (data == null) return 0;
            switch (condition)
            {
                case ProductCondition.Bozuk:
                    // Hasar arttıkça değer, bozuk alış aralığının altına doğru iner.
                    return Mathf.RoundToInt(Mathf.Lerp(data.BuyBroken.max, data.BuyBroken.min, damage));
                case ProductCondition.Saglam:
                    return data.SellOriginal.Middle;
                case ProductCondition.Tamirli:
                    return data.SellOriginal.min; // Tamir görmüş ürün sağlamdan biraz ucuza gider.
                case ProductCondition.Sahte:
                    return data.CanBeFaked ? data.SellFake.Middle : 0;
                default:
                    return 0;
            }
        }

        /// <summary>Kısa hâl yazısı (ör. "bozuk %45").</summary>
        public string ConditionLabel()
        {
            switch (condition)
            {
                case ProductCondition.Bozuk: return "bozuk %" + Mathf.RoundToInt(damage * 100f);
                case ProductCondition.Saglam: return "sağlam";
                case ProductCondition.Tamirli: return "tamirli";
                case ProductCondition.Sahte: return "sahte";
                default: return "parçalanmış";
            }
        }

        private void RefreshLabel()
        {
            if (_pickup == null || data == null) return;
            _pickup.SetDisplayName(data.DisplayName + " (" + ConditionLabel() + ")");
        }
    }
}
