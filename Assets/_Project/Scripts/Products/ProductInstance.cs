// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductInstance.cs
// Mekanik: Sahnedeki tek ürün: hangi ürün olduğu, hâli (sağlam, bozuk, hurda, sahte) ve hasarı;
//          başlangıç hâli mantıklı rastgelelikle seçilir.
// Neden:   İkinci el ürünlerin çoğu bozuk, bazısı sağlam, nadiren sahte: oyuncunun her ürünü
//          incelemesi gereksin diye.
// ============================================================================

using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>Oyuncunun yoklama sonucu kararı (gerçek hâl değil, oyuncunun inandığı).</summary>
    public enum AuthenticityVerdict { Bilinmiyor = 0, Orijinal = 1, Sahte = 2 }

    /// <summary>Yoklamada bir detayın sonucu. "Sahte" kesindir; "Belirsiz" iki ürün türünde de çıkabilir.</summary>
    public enum TellResult { Orijinal = 0, Sahte = 1, Belirsiz = 2 }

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
        [Tooltip("Sahte ürünün orijinale benzerliği (0-1). Satış değerini ve ileride şüpheyi belirler.")]
        [Range(0f, 1f)] [SerializeField] private float fakeQuality = 0.5f;

        [Tooltip("Bizim ürettiğimiz çakma ürünün adı (ör. 'Kaysı Fon 18 Pro'). Boşsa ürünün kendi adı.")]
        [SerializeField] private string customName = "";
        [Tooltip("Bu ürünü biz mi ürettik (çakma)? Değilse sahte başkasınındır.")]
        [SerializeField] private bool madeByPlayer;
        [Tooltip("Çakmada orijinal parça oranı (0-1): iyi malzemeyle yapılan detaylar orijinal parça sayılır.")]
        [Range(0f, 1f)] [SerializeField] private float originalPartRatio;

        [Header("Başlangıçta rastgele hâl")]
        [Tooltip("Açıksa oyun başlarken hâl ve hasar rastgele seçilir; kapalıysa yukarıdaki değerler kullanılır.")]
        [SerializeField] private bool randomizeOnStart = true;
        [Range(0f, 1f)] [SerializeField] private float chanceWorking = 0.25f;
        [Tooltip("Önceki sahibi farkında olmadan sahte satmış olabilir (sadece sahtesi yapılabilen ürünlerde).")]
        [Range(0f, 1f)] [SerializeField] private float chanceFake = 0.1f;
        [Tooltip("Hiç tamir edilemeyen hurda çıkma olasılığı (sadece sökülüp parçası kullanılır).")]
        [Range(0f, 1f)] [SerializeField] private float chanceJunk = 0.1f;
        [SerializeField] private Vector2 damageRange = new Vector2(0.2f, 0.9f);

        [Header("Yoklama")]
        [Tooltip("Bir detayın 'belirsiz' çıkma olasılığı (orijinalde de sahtede de).")]
        [Range(0f, 1f)] [SerializeField] private float unclearChance = 0.3f;

        private const int TellCount = 3;
        private readonly TellResult[] _tells = new TellResult[TellCount];
        private AuthenticityVerdict _verdict;
        private bool _certain; // Kendi atölyemizde yoklandıysa sonuç kesindir.
        private bool _hasFakeParts; // Tamirde sahte parça takıldı: daha ucuza gider.
        private Pickup _pickup;

        public ProductData Data => data;
        public ProductCondition Condition => condition;
        public float Damage => damage;
        public float FakeQuality => fakeQuality;
        public bool MadeByPlayer => madeByPlayer;
        public string DisplayName => !string.IsNullOrEmpty(customName) ? customName : (data != null ? data.DisplayName : name);
        public bool IsFake => condition == ProductCondition.Sahte;
        public bool IsHeld => _pickup != null && _pickup.IsHeld;
        public bool HasFakeParts => _hasFakeParts;
        /// <summary>Çakmada orijinal parça oranı (0-1). Başka ürünlerde anlamsız.</summary>
        public float OriginalPartRatio => originalPartRatio;

        /// <summary>Tamirde sahte parça kullanıldı.</summary>
        public void MarkFakeParts()
        {
            _hasFakeParts = true;
            RefreshLabel();
        }
        public AuthenticityVerdict Verdict => _verdict;
        public bool IsCertain => _certain || madeByPlayer;

        /// <summary>Kendi atölyemizde yeniden (kesin) yoklanabilir mi? Satıcıda belirsiz kalan ürün evde kesinleşir.</summary>
        public bool CanInspectAtHome => condition != ProductCondition.Hurda && !madeByPlayer && !_certain && data != null && data.CanBeFaked;

        /// <summary>Sahte olup olmadığı bilinmiyorsa yoklanabilir. Kendi çakmamızı ve sahtesi yapılamayan ürünleri zaten biliriz.</summary>
        public bool NeedsInspection => condition != ProductCondition.Hurda && !madeByPlayer && _verdict == AuthenticityVerdict.Bilinmiyor && data != null && data.CanBeFaked;

        /// <summary>Oyuncunun gördüğü hâl: yoklanmamış (ya da "orijinal" denmiş) sahte ürün sağlam görünür.</summary>
        public ProductCondition ShownCondition
        {
            get
            {
                if (condition != ProductCondition.Sahte) return _verdict == AuthenticityVerdict.Sahte ? ProductCondition.Sahte : condition;
                return madeByPlayer || _verdict == AuthenticityVerdict.Sahte ? ProductCondition.Sahte : ProductCondition.Saglam;
            }
        }

        /// <summary>Yoklamada i. detayın sonucu. Ürün başına bir kez belirlenir, tekrar bakınca değişmez.</summary>
        public TellResult TellAt(int index) => index >= 0 && index < TellCount ? _tells[index] : TellResult.Belirsiz;

        /// <summary>Bir detay bile kesin sahte çıktıysa ürün kesin sahtedir.</summary>
        public bool HasFakeTell
        {
            get
            {
                for (int i = 0; i < TellCount; i++) if (_tells[i] == TellResult.Sahte) return true;
                return false;
            }
        }

        /// <summary>Yoklamaya göre orijinal olma tahmini (%): orijinal detay 1, belirsiz 0.5 sayılır. 3 orijinal = %100, 3 belirsiz = %50.</summary>
        public int OriginalChancePct
        {
            get
            {
                if (HasFakeTell) return 0;
                float score = 0f;
                for (int i = 0; i < TellCount; i++) score += _tells[i] == TellResult.Orijinal ? 1f : 0.5f;
                return Mathf.RoundToInt(score / TellCount * 100f);
            }
        }

        /// <summary>Oyuncu yoklamadan sonra karar verir. Gerçeği değiştirmez; sadece yazıyı ve tahmini değeri.</summary>
        public void SetVerdict(AuthenticityVerdict verdict) => SetVerdict(verdict, false);

        /// <summary>certain = kendi atölyemizde kesin sonuç (gerçeğin kendisi).</summary>
        public void SetVerdict(AuthenticityVerdict verdict, bool certain)
        {
            _certain = certain;
            _verdict = verdict;
            RefreshLabel();
        }

        private void Awake()
        {
            _pickup = GetComponent<Pickup>();
            if (data == null)
            {
                Debug.LogError("[ProductInstance] ProductData atanmadı.", this);
                return;
            }
            if (randomizeOnStart) RollStartingCondition();
            RollTells();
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
                fakeQuality = Random.Range(0.3f, 0.8f); // Önceki sahibinin yaptığı sahte.
            }
            else if (roll < chanceFake + chanceWorking)
            {
                condition = ProductCondition.Saglam;
            }
            else if (roll < chanceFake + chanceWorking + chanceJunk && data.Parts.Length > 0)
            {
                condition = ProductCondition.Hurda;
                damage = 1f;
            }
            else
            {
                condition = ProductCondition.Bozuk;
                damage = Random.Range(damageRange.x, damageRange.y);
            }
        }

        // Sahtede: kötü yapılmışsa detay kesin "sahte" çıkar (benzerlik %30 → ~%49, %80 → ~%14), bazen "belirsiz", kalanı orijinal gibi.
        // Orijinalde: hiç "sahte" çıkmaz; bazen "belirsiz". Yani iyi bir sahte 3 orijinal detayla da kandırabilir.
        private void RollTells()
        {
            bool fake = condition == ProductCondition.Sahte;
            float fakeChance = fake ? (1f - fakeQuality) * 0.7f : 0f;
            for (int i = 0; i < TellCount; i++)
            {
                float roll = Random.value;
                if (roll < fakeChance) _tells[i] = TellResult.Sahte;
                else if (roll < fakeChance + unclearChance) _tells[i] = TellResult.Belirsiz;
                else _tells[i] = TellResult.Orijinal;
            }
        }

        /// <summary>Çakma üretimi bitince çağrılır: farklı isimli, orijinale benzeyen kendi ürünümüz.</summary>
        public void MakeKnockoff(string knockoffName, float similarity, float originalParts)
        {
            customName = knockoffName;
            madeByPlayer = true;
            originalPartRatio = Mathf.Clamp01(originalParts);
            MakeFake(similarity);
        }

        /// <summary>
        /// Öğretici için: bit pazarında etiketinde açıkça "sahte" yazan ürün (oyuncu sökmeyi öğrensin diye).
        /// Gerçekten sahte olur ve sonucu kesin bilinir; en az bir detayı kesin sahte çıkar.
        /// </summary>
        public void MakeTutorialFake()
        {
            condition = ProductCondition.Sahte;
            fakeQuality = Random.Range(0.3f, 0.5f);
            damage = 0f;
            RollTells();
            _tells[0] = TellResult.Sahte;
            SetVerdict(AuthenticityVerdict.Sahte, true);
        }

        /// <summary>Sahte yapma mini oyunu bitince çağrılır.</summary>
        public void MakeFake(float quality)
        {
            fakeQuality = Mathf.Clamp01(quality);
            damage = 0f;
            condition = ProductCondition.Sahte;
            RefreshLabel();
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
            switch (ShownCondition)
            {
                case ProductCondition.Bozuk:
                    // Hasar arttıkça değer, bozuk alış aralığının altına doğru iner.
                    return Mathf.RoundToInt(Mathf.Lerp(data.BuyBroken.max, data.BuyBroken.min, damage));
                case ProductCondition.Saglam:
                    return data.SellOriginal.Middle;
                case ProductCondition.Tamirli:
                    // Tamir görmüş ürün sağlamdan biraz ucuza gider; sahte parçalıysa daha da ucuza.
                    return _hasFakeParts ? Mathf.RoundToInt(data.SellOriginal.min * 0.75f) : data.SellOriginal.min;
                case ProductCondition.Hurda:
                    return Mathf.RoundToInt(data.BuyBroken.min * 0.5f); // Sadece parça değeri.
                case ProductCondition.Sahte:
                    // Benzerlik arttıkça değer, sahte satış aralığının üstüne çıkar.
                    return data.CanBeFaked ? Mathf.RoundToInt(Mathf.Lerp(data.SellFake.min, data.SellFake.max, fakeQuality)) : 0;
                default:
                    return 0;
            }
        }

        /// <summary>Kısa hâl yazısı (ör. "bozuk %45").</summary>
        public string ConditionLabel()
        {
            // Sahtelik ve orijinallik yüzdesi yan yana, toplamı 100 (ör. "sahte %45 · %55 orijinal").
            // Çakma orijinalin kopyası değil, kendi ürünümüz: içindeki parçaların ne kadarı orijinal, ne kadarı sahte.
            if (madeByPlayer)
            {
                int originalPct = Mathf.RoundToInt(originalPartRatio * 100f);
                return "çakma · parça %" + originalPct + " orijinal, %" + (100 - originalPct) + " sahte";
            }
            if (_certain && _verdict == AuthenticityVerdict.Sahte) return "sahte " + SplitPct(QualityPct);
            if (_verdict == AuthenticityVerdict.Sahte)
                return HasFakeTell ? "sahte " + SplitPct(QualityPct) : "sahte? " + SplitPct(OriginalChancePct);
            string shown;
            switch (ShownCondition)
            {
                case ProductCondition.Bozuk: shown = "bozuk %" + Mathf.RoundToInt(damage * 100f); break;
                case ProductCondition.Saglam: shown = "sağlam"; break;
                case ProductCondition.Tamirli: shown = _hasFakeParts ? "tamirli (sahte parça)" : "tamirli"; break;
                case ProductCondition.Hurda: shown = "hurda"; break;
                default: shown = "parçalanmış"; break;
            }
            if (_certain && _verdict == AuthenticityVerdict.Orijinal) return shown + " · orijinal";
            if (_verdict == AuthenticityVerdict.Orijinal)
                return shown + " · %" + (100 - OriginalChancePct) + " sahte · %" + OriginalChancePct + " orijinal";
            return NeedsInspection ? shown + " · belirsiz" : shown; // Belirsiz: orijinal de olabilir sahte de; yoklamak lazım.
        }

        private int QualityPct => Mathf.RoundToInt(fakeQuality * 100f);

        // originalPct = orijinale benzerlik / orijinal olma tahmini; kalan sahtelik.
        private static string SplitPct(int originalPct) => "%" + (100 - originalPct) + " · %" + originalPct + " orijinal";

        /// <summary>Görünen adı değiştir (ör. kutudan çıkan "Kayısı Fon 18 Pro (eSIM)").</summary>
        public void SetCustomName(string newName)
        {
            customName = newName ?? "";
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (_pickup == null || data == null) return;
            _pickup.SetDisplayName(DisplayName + " (" + ConditionLabel() + ")");
        }
    }
}
