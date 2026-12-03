// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductBox.cs
// Mekanik: Ürün kutusu: mühür bantları ve açılır kapak; [F] ile kutu açma ekranını açar. Mühür bir
//          kez yırtılınca geri gelmez.
// Neden:   'Mühürlü kutu' değeri etkiler: açılmamış ürün daha değerli, açılmış kutu açık sayılır.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Ürün kutusu: mühür bantları ve açılır kapak. [F] ile kutu açma ekranı (BoxUnboxing) açılır;
    /// orada kutu çevrilir, mühürler sürüklenerek yırtılır, kapak sürüklenerek açılır/kapanır.
    /// Mühür bir kez yırtılınca geri gelmez (kutu "açılmış" sayılır). Açık kutu eline alınırsa kapak kapanır.
    /// Sahnede kurulum gerekmez: oyun başlarken içinde "SM_Kutu_Kapak" parçası olan her eşyaya kendiliğinden eklenir.
    /// İleride: mühürlü kutu "sıfır" sayılıp daha pahalı satılacak; sahte mühür yoklamada ele veren detay olacak.
    /// </summary>
    [RequireComponent(typeof(Pickup))]
    public sealed class ProductBox : MonoBehaviour, ISecondaryInteractable, IHeldUse
    {
        public const string LidName = "SM_Kutu_Kapak";
        private const string SealPrefix = "SM_Muhur";

        [SerializeField] private string productName = "";
        [SerializeField] private float animSeconds = 0.9f;
        [SerializeField] private float liftHeightM = 0.06f;
        [SerializeField] private float sideGapM = 0.015f;

        // Model adı → oyunda görünen ürün adı (dosya adında Türkçe karakter olmadığı için).
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "KayisiFon18Pro", "Kayısı Fon 18 Pro" },
            { "KayisiTablaAir", "Kayısı Tabla Air" },
            { "KayisiSaat9", "Kayısı Saat 9" },
            { "SamsaraNebulaSaat", "Samsara Nebula Saat" },
            { "KayisiDefterAir", "Kayısı Defter Air" },
            { "KayisiCekirdek", "Kayısı Çekirdek" },
            { "SoyoOyunDuragi5", "Soyo Oyun Durağı 5" },
            { "BoskoProMatkap", "Bosko Pro 18V Matkap" },
        };

        // Model adı → kutudan çıkan ürünün verisinde (kimlik ya da prefab adı) geçen kelime.
        private static readonly Dictionary<string, string> ContentKeys = new Dictionary<string, string>
        {
            { "KayisiFon18Pro", "telefon" },
            { "KayisiTablaAir", "tablet" },
            { "KayisiSaat9", "kayisi_saat" },   // ürün kaydı yok: kutudaki modelden çıkar
            { "SamsaraNebulaSaat", "akilli_saat" },
            { "KayisiDefterAir", "laptop" },
            { "KayisiCekirdek", "kulaklik" },
            { "SoyoOyunDuragi5", "konsol" },
            { "BoskoProMatkap", "matkap" },
        };

        [Tooltip("Kutudan çıkan ürünün ProductData kimliğinde ya da prefab adında geçen kelime.")]
        [SerializeField] private string contentProductKey = "";

        // Kutunun içindeki ürünün model parçaları (Blender'da kutuya yerleştirilen telefon).
        private static readonly HashSet<string> ContentNames = new HashSet<string>
        {
            "SM_Cerceve", "SM_Tuslar", "SM_ArkaKapak", "SM_Kamera", "SM_Ekran", "SM_EkranDetay", "SM_SimTepsisi",
            "SM_Tab_Cerceve", "SM_Tab_Tuslar", "SM_Tab_ArkaKapak", "SM_Tab_Kamera", "SM_Tab_Ekran", "SM_Tab_EkranDetay",
            "SM_Saat_Kasa", "SM_Saat_Ekran", "SM_Saat_Tuslar", "SM_Saat_Sensor", "SM_Saat_Kayis",
            "SM_Sam_Kasa", "SM_Sam_Cerceve", "SM_Sam_Ekran", "SM_Sam_Tuslar", "SM_Sam_Sensor", "SM_Sam_Kayis",
            "SM_Def_Govde", "SM_Def_Tuslar", "SM_Def_Kapak", "SM_Def_Ekran",
            "SM_Cek_Kasa", "SM_Cek_Kapak", "SM_Cek_Kulaklik_Sol", "SM_Cek_Kulaklik_Sag",
            "SM_Soyo_Govde", "SM_Soyo_Cati",
            "SM_Bosko_Matkap",
        };

        // Kutudaki ayrı aksesuarlar: model adı → oyunda görünen ad. Üründen ayrı çıkar, ayrı geri konur.
        private static readonly Dictionary<string, string> AccessoryNames = new Dictionary<string, string>
        {
            { "SM_Kalem", "Kayısı Kalem" },
            { "SM_Sarj", "Kayısı Saat Şarj Kablosu" },
            { "SM_SarjDisk", "Samsara Şarj Diski" },
            { "SM_Defter_Sarj", "Kayısı USB-C Şarj Aleti" },
            { "SM_Defter_Kablo", "Kayısı USB-C Kablo" },
            { "SM_Cek_Kablo", "Kayısı Çekirdek USB-C Kablo" },
            { "SM_Soyo_Kol", "Soyo Kablosuz Kol" },
            { "SM_Soyo_HDMI", "Soyo HDMI Kablo" },
            { "SM_Soyo_Guc", "Soyo Güç Kablosu" },
            { "SM_Bosko_Batarya", "Bosko Pro 18V Batarya" },
            { "SM_Bosko_Sarj", "Bosko Pro Şarj Aleti" },
        };

        private sealed class Accessory
        {
            public GameObject Model;
            public Renderer Renderer;
            public string Key, DisplayName;
            public bool Present = true;
            public GameObject Stored; // Geri konan eşyanın kendisi.
        }

        private Pickup _pickup;
        private Transform _lid;
        // İki kapaklı çanta (matkap seti gibi): ikinci kapak + iki menteşe işareti. Kapaklar kitap gibi yanlara 180° açılır.
        public const string Lid2Name = "SM_Kutu_Kapak2";
        private Transform _lid2;
        private bool _hinged;
        private Vector3 _hinge1, _hinge2, _axis1, _axis2, _closedPos2;
        private Quaternion _closedRot2;
        private float _sign1, _sign2;
        private readonly List<GameObject> _content = new List<GameObject>(8);
        private readonly List<Renderer> _contentRenderers = new List<Renderer>(8);
        private GameObject _stored; // Kutuya geri konan eşyanın kendisi (kapalı tutulur, çıkarınca aynısı gelir).
        private readonly List<Accessory> _accessories = new List<Accessory>(2);
        private readonly List<Renderer> _presentRenderers = new List<Renderer>(16);
        private readonly List<Renderer> _seals = new List<Renderer>(2);
        private Vector3 _closedPos, _pivotLocal, _openAxisLocal, _liftLocal, _slideLocal;
        private Quaternion _closedRot;
        private float _t;      // 0 = kapalı, 1 = açık
        private int _dir;      // +1 açılıyor, -1 kapanıyor, 0 duruyor

        public bool IsSealed { get; private set; } = true;
        public bool IsOpen => _t > 0.5f;
        public bool Animating => _dir != 0;
        public Pickup Pickup => _pickup;
        public Transform Lid => _lid;

        // Kapağın bütün parçaları (iki kapaklı çantada iki tane): sürükleme, parlatma ve tepsi kontrolü için.
        public IEnumerable<Renderer> LidRenderers
        {
            get
            {
                if (_lid != null && _lid.TryGetComponent(out Renderer a)) yield return a;
                if (_lid2 != null && _lid2.TryGetComponent(out Renderer b)) yield return b;
            }
        }

        public bool IsLidRenderer(Renderer r) => r != null && (r.transform == _lid || (_lid2 != null && r.transform == _lid2));
        public IReadOnlyList<Renderer> Seals => _seals;
        public string ProductName => productName;
        /// <summary>Kutunun içinde ürün modeli var mı (boş kutu modeli değil).</summary>
        public bool HasContentModel => _content.Count > 0 || _accessories.Count > 0;
        /// <summary>Kutuda çıkarılabilecek bir şey (ürün ya da aksesuar) var mı.</summary>
        public bool HasAnyContent => HasProduct || _accessories.Exists(a => a.Present);
        /// <summary>Ürün şu an kutunun içinde mi.</summary>
        public bool HasProduct { get; private set; }
        /// <summary>SIM tepsisiz (eSIM) sürüm mü.</summary>
        public bool IsEsim { get; private set; }
        /// <summary>Şu an kutuda duran (çıkarılabilir) parçaların renderer'ları.</summary>
        public IReadOnlyList<Renderer> ContentRenderers
        {
            get
            {
                _presentRenderers.Clear();
                if (HasProduct) _presentRenderers.AddRange(_contentRenderers);
                foreach (Accessory a in _accessories) if (a.Present && a.Renderer != null) _presentRenderers.Add(a.Renderer);
                return _presentRenderers;
            }
        }
        /// <summary>Kutunun yerelinde ön yüzün (kapak üstü) yönü.</summary>
        public Vector3 FrontLocal { get; private set; } = Vector3.up;
        /// <summary>Kutunun yerelinde ön yüz görselinin "yukarısı" (uzun eksen).</summary>
        public Vector3 ImageUpLocal { get; private set; } = Vector3.forward;
        /// <summary>Kutunun yerelinde merkezi (dönme noktası).</summary>
        public Vector3 CenterLocal { get; private set; }

        public string SecondaryPrompt => IsSealed ? "[F]  Kutuyu aç (mühürlü)" : IsOpen ? "[F]  Kutuyu topla" : "[F]  Kutuyu aç";

        /// <summary>Kapağın açıklığı (0-1); kutu açma ekranında sürüklerken doğrudan verilir.</summary>
        public float LidT
        {
            get => _t;
            set { _t = Mathf.Clamp01(value); _dir = 0; Apply(); }
        }

        // ---------------- Kendiliğinden kurulum ----------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToBoxes()
        {
            Pickup[] all = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetComponent<ProductBox>() != null) continue;
                if (FindDeep(all[i].transform, LidName) != null) all[i].gameObject.AddComponent<ProductBox>();
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private void Awake()
        {
            _pickup = GetComponent<Pickup>();
            _lid = FindDeep(transform, LidName);
            if (_lid == null) { enabled = false; return; }
            CollectSeals(transform);
            CollectContent(transform);
            HasProduct = _content.Count > 0;
            // eSIM sadece telefon için anlamlı: telefon parçası var ama SIM tepsisi yok.
            IsEsim = HasProduct && _content.Exists(g => g.name == "SM_Cerceve") && !_content.Exists(g => g.name == "SM_SimTepsisi");
            if (string.IsNullOrEmpty(contentProductKey) && ContentKeys.TryGetValue(ModelKey(), out string ck)) contentProductKey = ck;
            if (string.IsNullOrEmpty(productName)) productName = GuessName();
            ComputeAxes();
            _lid2 = FindDeep(transform, Lid2Name);
            Transform m1 = FindDeep(transform, "Kapak_Mentese"), m2 = FindDeep(transform, "Kapak2_Mentese");
            if (m1 != null) SetupHinged(m1, m2);
            else ComputeLidPoses();
            RefreshName();
        }

        private void CollectContent(Transform t)
        {
            if (AccessoryNames.TryGetValue(t.name, out string accName))
            {
                _accessories.Add(new Accessory { Model = t.gameObject, Renderer = t.GetComponent<Renderer>(), Key = t.name, DisplayName = accName });
                return;
            }
            if (ContentNames.Contains(t.name))
            {
                _content.Add(t.gameObject);
                if (t.TryGetComponent(out Renderer r)) _contentRenderers.Add(r);
                return;
            }
            for (int i = 0; i < t.childCount; i++) CollectContent(t.GetChild(i));
        }

        private void CollectSeals(Transform t)
        {
            if (t.name.StartsWith(SealPrefix) && t.TryGetComponent(out Renderer r))
            {
                r.sharedMaterial = GlossyOf(r.sharedMaterial);
                _seals.Add(r);
            }
            for (int i = 0; i < t.childCount; i++) CollectSeals(t.GetChild(i));
        }

        // Mühür bandı parlak sticker gibi görünsün: kutunun mat karton malzemesinin parlak kopyası (malzeme başına bir tane).
        private static readonly Dictionary<Material, Material> GlossyCache = new Dictionary<Material, Material>();
        private static Material GlossyOf(Material src)
        {
            if (src == null) return null;
            if (GlossyCache.TryGetValue(src, out Material m) && m != null) return m;
            m = new Material(src) { name = src.name + " (Mühür)" };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.8f);
            GlossyCache[src] = m;
            return m;
        }

        private string ModelKey()
        {
            string raw = gameObject.name.Replace("(Clone)", "").Trim();
            int cut = raw.IndexOf("_Kutu");
            return cut > 0 ? raw.Substring(0, cut) : raw;
        }

        private string GuessName()
        {
            string raw = gameObject.name.Replace("(Clone)", "").Trim();
            string key = ModelKey();
            string name = Names.TryGetValue(key, out string n) ? n : key;
            return raw.Contains("_eSIM") ? name + " (eSIM)" : name;
        }

        // Parçanın mesh sınırları, verilen dönüşümün yerel uzayında (dünya eksenli AABB değil: kutu yan yatmışsa da doğru).
        private static bool LocalBounds(Transform space, Transform part, out Bounds b)
        {
            b = default; bool any = false;
            foreach (MeshFilter mf in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds; Vector3 c = mb.center, e = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 q = space.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return any;
        }

        // Kutunun yerel eksenleri modelden çıkar (dünyanın yukarısından değil): kutu yan yatık, ters ya da elde
        // dönmüş olsa da ön yüz = tabandan kapağa doğru, tabanın en ince ekseni.
        private void ComputeAxes()
        {
            CenterLocal = LocalBounds(transform, transform, out Bounds all) ? all.center : Vector3.zero;
            Vector3 front = Vector3.zero;
            Transform taban = FindDeep(transform, "SM_Kutu_Taban");
            if (taban != null && LocalBounds(transform, taban, out Bounds tb) && LocalBounds(transform, _lid, out Bounds lb))
            {
                Vector3 sz = tb.size;
                int ax = sz.x <= sz.y && sz.x <= sz.z ? 0 : sz.y <= sz.z ? 1 : 2;
                float sgn = lb.center[ax] - tb.center[ax];
                front[ax] = sgn >= 0f ? 1f : -1f;
            }
            else
            {
                Vector3 up = transform.InverseTransformDirection(Vector3.up);
                int ua = Largest(up); front[ua] = Mathf.Sign(up[ua]);
            }
            FrontLocal = front;
            Renderer onSeal = null, backSeal = null;
            foreach (Renderer s in _seals)
            {
                if (s.name.Contains("_On")) onSeal = s;
                else if (s.name.Contains("_Arka")) backSeal = s;
            }
            // Tek uzun bantlı kutularda yön, modeldeki "Yon_Yukari" işaretinden (görselin yukarı ucu).
            Transform marker = FindDeep(transform, "Yon_Yukari");
            if (marker != null)
            {
                Vector3 m = transform.InverseTransformPoint(marker.position) - CenterLocal;
                m -= Vector3.Project(m, FrontLocal);
                int mx = Largest(m);
                if (m.sqrMagnitude > 1e-8f) { Vector3 sn = Vector3.zero; sn[mx] = Mathf.Sign(m[mx]); ImageUpLocal = sn; }
            }
            else if (onSeal != null && backSeal != null)
            {
                // Mühürler uçlarda ama yana kaydırılmış (logoyu kapatmasın); aradaki çizgi çapraz olur.
                // Bu yüzden yönü kutunun eksenine oturt: en baskın yerel eksen + işareti.
                Vector3 d = transform.InverseTransformVector(backSeal.bounds.center - onSeal.bounds.center);
                d -= Vector3.Project(d, FrontLocal);
                int ax = Largest(d);
                Vector3 snapped = Vector3.zero; snapped[ax] = Mathf.Sign(d[ax]);
                if (d.sqrMagnitude > 1e-8f) ImageUpLocal = snapped;
            }
        }

        // Açılış, gerçek kutu gibi: kapak önce dümdüz yukarı kalkar (kutudan tamamen çıkar), yana kayar,
        // havada kendi uzun ekseni etrafında ters döner, sonra kutunun yanına iner. Hiçbir an kutunun içinden geçmez.
        private void ComputeLidPoses()
        {
            Transform parent = _lid.parent;
            _closedPos = _lid.localPosition;
            _closedRot = _lid.localRotation;
            if (!LocalBounds(parent, _lid, out Bounds lb)) lb = new Bounds(_lid.localPosition, Vector3.one * 0.05f);
            Vector3 ex = lb.extents;
            Vector3 upDir = parent.InverseTransformDirection(transform.TransformDirection(FrontLocal));
            int upAxis = Largest(upDir);
            float upS = Mathf.Sign(upDir[upAxis]);
            int a = (upAxis + 1) % 3, b = (upAxis + 2) % 3;
            int longAxis = ex[a] >= ex[b] ? a : b;
            int sideAxis = longAxis == a ? b : a;
            _openAxisLocal = Vector3.zero; _openAxisLocal[longAxis] = 1f;
            _pivotLocal = lb.center;
            float w = ex[sideAxis], h = ex[upAxis], diag = Mathf.Sqrt(w * w + h * h);
            float gap = sideGapM / Mathf.Max(0.0001f, parent.lossyScale[sideAxis]);
            // Yükseklik: gövdeden tamamen çıksın ve dönerken alt ucu masaya değmesin.
            float lift = Mathf.Max(2f * h, diag - h) + gap * 0.5f;
            _liftLocal = Vector3.zero; _liftLocal[upAxis] = upS * lift;
            // Yana kayma: dönerken en yakın köşesi bile kutunun kenarından dışarıda kalsın.
            _slideLocal = Vector3.zero; _slideLocal[sideAxis] = w + diag + gap;
        }

        // Menteşeli kapak: kapağın uzun kenarı boyunca, menteşe noktasından geçen eksen; dönüş yönü kapağın önce yukarı kalkacağı taraf.
        private void SetupHinged(Transform m1, Transform m2)
        {
            _hinged = true;
            Transform parent = _lid.parent;
            Vector3 up = parent.InverseTransformDirection(transform.TransformDirection(FrontLocal)).normalized;
            Door(_lid, m1, up, out _hinge1, out _axis1, out _sign1);
            _closedPos = _lid.localPosition; _closedRot = _lid.localRotation;
            if (_lid2 != null && m2 != null)
            {
                Door(_lid2, m2, up, out _hinge2, out _axis2, out _sign2);
                _closedPos2 = _lid2.localPosition; _closedRot2 = _lid2.localRotation;
            }
            else _lid2 = null;
        }

        private void Door(Transform door, Transform marker, Vector3 up, out Vector3 hinge, out Vector3 axis, out float sign)
        {
            Transform parent = door.parent;
            hinge = parent.InverseTransformPoint(marker.position);
            if (!LocalBounds(parent, door, out Bounds b)) b = new Bounds(door.localPosition, Vector3.one * 0.05f);
            int ua = Largest(up), a = (ua + 1) % 3, c = (ua + 2) % 3;
            int la = b.extents[a] >= b.extents[c] ? a : c;
            axis = Vector3.zero; axis[la] = 1f;
            Vector3 r = b.center - hinge;
            sign = Vector3.Dot(Quaternion.AngleAxis(90f, axis) * r, up) >= 0f ? 1f : -1f;
        }

        private static int Largest(Vector3 v)
        {
            v = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            return v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2;
        }

        // ---------------- Etkileşim ----------------

        public bool CanSecondary(Interactor interactor) => enabled && !_pickup.IsHeld && interactor.Held == null && _dir == 0;

        public void Secondary(Interactor interactor) => BoxUnboxing.Get().Begin(this);

        // Elde bu kutunun ürünü/aksesuarı varken: [F] kutu açma ekranını açar, kutunun içine tıklayınca yerine girer.
        public string HeldPrompt => "[F]  Kutuya koy";
        public bool CanUseWithHeld(Interactor interactor) =>
            enabled && !_pickup.IsHeld && _dir == 0 && !IsSealed && Accepts(interactor.Held);
        public void UseWithHeld(Interactor interactor) => BoxUnboxing.Get().Begin(this);

        private const string BlockSealed = "(Mühürlü kutu)";
        private const string BlockFull = "(Kutuda yeri dolu)";
        private const string BlockWrong = "(Bu kutuya ait değil)";
        private const string BlockBusy = "(Kutu açılıp kapanıyor)";

        // Neden koyamadığını yazar; böylece oyuncu (ve biz) sebebi görür.
        public string HeldBlockedReason(Interactor interactor)
        {
            Pickup item = interactor.Held;
            if (!enabled || _pickup.IsHeld || item == null || !HasContentModel) return null;
            if (_dir != 0) return BlockBusy;
            if (IsSealed) return BlockSealed;
            if (item.TryGetComponent(out BoxAccessoryTag tag))
                return _accessories.Exists(a => a.Key == tag.Key) ? BlockFull : BlockWrong;
            if (BelongsHere(item) || (item.TryGetComponent(out ProductInstance p) && Matches(p.Data))) return HasProduct ? BlockFull : null;
            return BlockWrong;
        }

        // Bu kutudan çıkmış (ya da aynı türden kutudan çıkmış) ürün mü.
        private bool BelongsHere(Pickup item) =>
            item.TryGetComponent(out BoxProductTag t) && !string.IsNullOrEmpty(contentProductKey) &&
            string.Equals(t.Key, contentProductKey, System.StringComparison.OrdinalIgnoreCase);

        /// <summary>Bir mühürü yırt (kutu açma ekranı çağırır). Hepsi yırtılınca kutu "açılmış" olur.</summary>
        public void TearSeal(Renderer seal)
        {
            if (seal != null) seal.gameObject.SetActive(false);
            foreach (Renderer s in _seals) if (s != null && s.gameObject.activeSelf) return;
            if (!IsSealed) return;
            IsSealed = false;
            RefreshName();
            Debug.Log("[Kutu] " + productName + ": mühür yırtıldı, kutu artık açılmış.");
        }

        /// <summary>Kapağı animasyonla aç / kapat.</summary>
        public void AnimateLid(bool open) => _dir = open ? 1 : -1;

        private void RefreshName() =>
            _pickup.SetDisplayName(productName + " kutusu (" + (IsSealed ? "mühürlü" : "açılmış") +
                                   (HasContentModel && !HasAnyContent ? ", boş" : "") + ")");

        /// <summary>Işının değdiği parçayı (ürün ya da aksesuar) çıkarır. Hiçbirine değmiyorsa null.</summary>
        public GameObject TakeUnder(Ray ray, Vector3 position, Quaternion rotation)
        {
            float best = float.MaxValue; Accessory bestAcc = null; bool product = false;
            if (HasProduct)
                foreach (Renderer r in _contentRenderers)
                    if (r != null && r.gameObject.activeInHierarchy && r.bounds.IntersectRay(ray, out float d) && d < best) { best = d; product = true; }
            foreach (Accessory a in _accessories)
                if (a.Present && a.Renderer != null && a.Renderer.bounds.IntersectRay(ray, out float d) && d < best) { best = d; bestAcc = a; product = false; }
            if (bestAcc != null) return TakeAccessory(bestAcc, position, rotation);
            return product ? TakeProduct(position, rotation) : null;
        }

        private GameObject TakeAccessory(Accessory a, Vector3 position, Quaternion rotation)
        {
            GameObject item = a.Stored;
            a.Stored = null;
            if (item == null)
            {
                item = SpawnFromModels(new List<GameObject> { a.Model }, new List<Renderer> { a.Renderer }, a.DisplayName, 0.02f);
                item.AddComponent<BoxAccessoryTag>().Key = a.Key;
            }
            item.transform.SetPositionAndRotation(position, rotation);
            a.Model.SetActive(false);
            a.Present = false;
            RefreshName();
            return item;
        }

        /// <summary>Elindeki eşyayı kutuya geri koy (ürün ya da aksesuar).</summary>
        public void PutBack(Pickup item)
        {
            if (item == null) return;
            if (item.TryGetComponent(out BoxAccessoryTag tag))
            {
                Accessory a = _accessories.Find(x => x.Key == tag.Key && !x.Present);
                if (a == null) return;
                a.Stored = item.gameObject;
                item.gameObject.SetActive(false);
                a.Model.SetActive(true);
                a.Present = true;
                RefreshName();
                return;
            }
            PutProductBack(item.gameObject);
        }

        // ---------------- İçindeki ürün ----------------

        /// <summary>
        /// Ürünü kutudan çıkarır: kutudaki model gizlenir, yerine gerçek ürün eşyası gelir (kapalı döner; açmak çağırana kalmış).
        /// Daha önce kutuya geri konmuş bir eşya varsa aynısı döner (kırık telefonu kutuya koyup yeni çıkarmak olmasın).
        /// </summary>
        public GameObject TakeProduct(Vector3 position, Quaternion rotation)
        {
            if (!HasProduct) return null;
            GameObject item = _stored;
            _stored = null;
            if (item == null) item = SpawnProduct(position, rotation);
            else item.transform.SetPositionAndRotation(position, rotation);
            if (item == null) return null;
            if (!string.IsNullOrEmpty(contentProductKey) && !item.TryGetComponent(out BoxProductTag _))
                item.AddComponent<BoxProductTag>().Key = contentProductKey; // Geri koyarken tanınsın.
            SetContentVisible(false);
            HasProduct = false;
            RefreshName();
            return item;
        }

        /// <summary>Elindeki eşya bu kutuya girer mi (aynı tür ürün).</summary>
        public bool Accepts(Pickup item)
        {
            if (item == null || !HasContentModel) return false;
            if (item.TryGetComponent(out BoxAccessoryTag tag)) return _accessories.Exists(a => a.Key == tag.Key && !a.Present);
            if (HasProduct || _content.Count == 0) return false;
            if (BelongsHere(item)) return true;
            if (!item.TryGetComponent(out ProductInstance p) || p.Data == null) return false;
            return Matches(p.Data);
        }

        /// <summary>Eşyayı kutuya geri koy (eşya saklanır, kutudaki model görünür).</summary>
        public void PutProductBack(GameObject item)
        {
            if (item == null || HasProduct) return;
            _stored = item;
            item.SetActive(false);
            SetContentVisible(true);
            HasProduct = true;
            RefreshName();
        }

        private void SetContentVisible(bool visible)
        {
            foreach (GameObject g in _content) if (g != null) g.SetActive(visible);
        }

        private bool Matches(ProductData d) =>
            d != null && !string.IsNullOrEmpty(contentProductKey) &&
            ((d.Id ?? "").IndexOf(contentProductKey, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
             (d.Prefab != null && d.Prefab.name.IndexOf(contentProductKey, System.StringComparison.OrdinalIgnoreCase) >= 0));

        private GameObject SpawnProduct(Vector3 position, Quaternion rotation)
        {
            // Sahnede kullanılan ürün verileri bellekte; telefonun verisini oradan bul.
            ProductData data = null;
            foreach (ProductData d in Resources.FindObjectsOfTypeAll<ProductData>())
                if (Matches(d) && d.Prefab != null) { data = d; break; }

            if (data != null)
            {
                GameObject go = Instantiate(data.Prefab, position, rotation);
                go.name = data.DisplayName + (IsEsim ? " (eSIM)" : "");
                if (go.TryGetComponent(out ProductInstance p))
                {
                    p.SetCondition(ProductCondition.Saglam); // Kutudan sıfır çıktı.
                    if (IsEsim) p.SetCustomName(data.DisplayName + " (eSIM)");
                }
                LaptopLid.AttachIfLaptop(go);
                go.SetActive(false);
                return go;
            }

            // Yedek: ürün verisi bulunamazsa kutudaki modelin kopyasından basit bir eşya yap.
            Debug.LogWarning("[Kutu] '" + contentProductKey + "' ürün verisi bulunamadı; kutudaki modelden basit eşya yapılıyor.", this);
            GameObject fallback = SpawnFromModels(_content, _contentRenderers, productName + (IsEsim ? " (eSIM)" : ""), 0.2f);
            fallback.transform.SetPositionAndRotation(position, rotation);
            LaptopLid.AttachIfLaptop(fallback);
            return fallback;
        }

        // Kutudaki modelin kopyasından basit, elle tutulur bir eşya yapar (kapalı döner).
        private GameObject SpawnFromModels(List<GameObject> models, List<Renderer> renderers, string displayName, float mass)
        {
            Bounds b = new Bounds(); bool first = true;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            var root = new GameObject(displayName);
            root.SetActive(false);
            root.transform.SetPositionAndRotation(b.center, transform.rotation);
            foreach (GameObject g in models)
                if (g != null) { GameObject c = Instantiate(g, root.transform, true); c.name = g.name; c.SetActive(true); }
            root.AddComponent<Rigidbody>().mass = mass;
            var col = root.AddComponent<BoxCollider>();
            Vector3 size = root.transform.InverseTransformVector(b.size);
            col.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            root.AddComponent<Pickup>();
            root.SetActive(true);
            root.GetComponent<Pickup>().SetDisplayName(displayName);
            root.SetActive(false);
            return root;
        }

        private void Update()
        {
            if (_dir == 0) return;
            _t = Mathf.Clamp01(_t + _dir * Time.deltaTime / Mathf.Max(0.05f, animSeconds));
            Apply();
            if ((_dir > 0 && _t >= 1f) || (_dir < 0 && _t <= 0f)) _dir = 0;
        }

        private static float Phase(float s, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, s));

        // 0-0.3 kalk, 0.3-0.6 yana kay, 0.6-0.85 ters dön, 0.85-1 in. Kapatırken aynı yol geriye.
        private void Apply()
        {
            float s = Mathf.Clamp01(_t);
            if (_hinged)
            {
                float p = Mathf.SmoothStep(0f, 1f, s);
                Quaternion r1 = Quaternion.AngleAxis(_sign1 * 180f * p, _axis1);
                _lid.localPosition = _hinge1 + r1 * (_closedPos - _hinge1);
                _lid.localRotation = r1 * _closedRot;
                if (_lid2 != null)
                {
                    Quaternion r2 = Quaternion.AngleAxis(_sign2 * 180f * p, _axis2);
                    _lid2.localPosition = _hinge2 + r2 * (_closedPos2 - _hinge2);
                    _lid2.localRotation = r2 * _closedRot2;
                }
                return;
            }
            Quaternion rot = Quaternion.AngleAxis(180f * Phase(s, 0.6f, 0.85f), _openAxisLocal);
            Vector3 offset = _liftLocal * (Phase(s, 0f, 0.3f) - Phase(s, 0.85f, 1f)) + _slideLocal * Phase(s, 0.3f, 0.6f);
            _lid.localPosition = _pivotLocal + offset + rot * (_closedPos - _pivotLocal);
            _lid.localRotation = rot * _closedRot;
        }
    }

    /// <summary>Kutudan çıkan aksesuarın hangi kutu parçası olduğunu tutar (geri koyarken eşleşme için).</summary>
    public sealed class BoxAccessoryTag : MonoBehaviour
    {
        public string Key;
    }

    /// <summary>Kutudan çıkan ürünün hangi tür kutuya ait olduğunu tutar (ürün verisi bulunamasa da geri konabilsin).</summary>
    public sealed class BoxProductTag : MonoBehaviour
    {
        public string Key;
    }
}
