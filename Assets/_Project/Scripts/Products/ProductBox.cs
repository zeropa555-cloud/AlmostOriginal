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
        [SerializeField] private float animSeconds = 0.5f;
        [SerializeField] private float liftHeightM = 0.06f;
        [SerializeField] private float sideGapM = 0.015f;

        // Model adı → oyunda görünen ürün adı (dosya adında Türkçe karakter olmadığı için).
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "KayisiFon18Pro", "Kayısı Fon 18 Pro" },
            { "KayisiTablaAir", "Kayısı Tabla Air" },
            { "KayisiSaat9", "Kayısı Saat 9" },
        };

        // Model adı → kutudan çıkan ürünün verisinde (kimlik ya da prefab adı) geçen kelime.
        private static readonly Dictionary<string, string> ContentKeys = new Dictionary<string, string>
        {
            { "KayisiFon18Pro", "telefon" },
            { "KayisiTablaAir", "tablet" },
            { "KayisiSaat9", "akilli_saat" },
        };

        [Tooltip("Kutudan çıkan ürünün ProductData kimliğinde ya da prefab adında geçen kelime.")]
        [SerializeField] private string contentProductKey = "";

        // Kutunun içindeki ürünün model parçaları (Blender'da kutuya yerleştirilen telefon).
        private static readonly HashSet<string> ContentNames = new HashSet<string>
        {
            "SM_Cerceve", "SM_Tuslar", "SM_ArkaKapak", "SM_Kamera", "SM_Ekran", "SM_EkranDetay", "SM_SimTepsisi",
            "SM_Tab_Cerceve", "SM_Tab_Tuslar", "SM_Tab_ArkaKapak", "SM_Tab_Kamera", "SM_Tab_Ekran", "SM_Tab_EkranDetay",
            "SM_Saat_Kasa", "SM_Saat_Ekran", "SM_Saat_Tuslar", "SM_Saat_Sensor", "SM_Saat_Kayis",
        };

        // Kutudaki ayrı aksesuarlar: model adı → oyunda görünen ad. Üründen ayrı çıkar, ayrı geri konur.
        private static readonly Dictionary<string, string> AccessoryNames = new Dictionary<string, string>
        {
            { "SM_Kalem", "Kayısı Kalem" },
            { "SM_Sarj", "Kayısı Saat Şarj Kablosu" },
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
        private readonly List<GameObject> _content = new List<GameObject>(8);
        private readonly List<Renderer> _contentRenderers = new List<Renderer>(8);
        private GameObject _stored; // Kutuya geri konan eşyanın kendisi (kapalı tutulur, çıkarınca aynısı gelir).
        private readonly List<Accessory> _accessories = new List<Accessory>(2);
        private readonly List<Renderer> _presentRenderers = new List<Renderer>(16);
        private readonly List<Renderer> _seals = new List<Renderer>(2);
        private Vector3 _closedPos, _openPos, _pivotLocal, _openAxisLocal;
        private Quaternion _closedRot;
        private float _t;      // 0 = kapalı, 1 = açık
        private int _dir;      // +1 açılıyor, -1 kapanıyor, 0 duruyor

        public bool IsSealed { get; private set; } = true;
        public bool IsOpen => _t > 0.5f;
        public bool Animating => _dir != 0;
        public Pickup Pickup => _pickup;
        public Transform Lid => _lid;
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
            ComputeLidPoses();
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

        // Kutunun yerel eksenleri: ön yüz = şu an dünya yukarısına bakan yön; görsel yukarısı = ön mühürden arka mühüre.
        private void ComputeAxes()
        {
            Bounds all = new Bounds(transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (first) { all = r.bounds; first = false; } else all.Encapsulate(r.bounds);
            }
            CenterLocal = transform.InverseTransformPoint(all.center);
            Vector3 up = transform.InverseTransformDirection(Vector3.up);
            int ua = Largest(up);
            Vector3 front = Vector3.zero; front[ua] = Mathf.Sign(up[ua]);
            FrontLocal = front; // Kutu masada hafif eğik dursa bile tam eksen.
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

        // Açık poz: kapak kendi merkezinden geçen uzun eksen etrafında 180° döner, kutunun yanına kayar.
        private void ComputeLidPoses()
        {
            Transform parent = _lid.parent;
            _closedPos = _lid.localPosition;
            _closedRot = _lid.localRotation;
            Renderer r = _lid.GetComponent<Renderer>();
            Bounds wb = r != null ? r.bounds : new Bounds(_lid.position, Vector3.one * 0.05f);
            Vector3 centerLocal = parent.InverseTransformPoint(wb.center);
            Vector3 ex = parent.InverseTransformVector(wb.extents);
            ex = new Vector3(Mathf.Abs(ex.x), Mathf.Abs(ex.y), Mathf.Abs(ex.z));
            int upAxis = Largest(parent.InverseTransformDirection(Vector3.up));
            int a = (upAxis + 1) % 3, b = (upAxis + 2) % 3;
            int longAxis = ex[a] >= ex[b] ? a : b;
            int sideAxis = longAxis == a ? b : a;
            _openAxisLocal = Vector3.zero; _openAxisLocal[longAxis] = 1f;
            _pivotLocal = centerLocal;
            Vector3 side = Vector3.zero; side[sideAxis] = 1f;
            float shift = ex[sideAxis] * 2f + sideGapM / Mathf.Max(0.0001f, parent.lossyScale[sideAxis]);
            Vector3 flipped = _pivotLocal + Quaternion.AngleAxis(180f, _openAxisLocal) * (_closedPos - _pivotLocal);
            _openPos = flipped + side * shift;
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
                go.SetActive(false);
                return go;
            }

            // Yedek: ürün verisi bulunamazsa kutudaki modelin kopyasından basit bir eşya yap.
            Debug.LogWarning("[Kutu] '" + contentProductKey + "' ürün verisi bulunamadı; kutudaki modelden basit eşya yapılıyor.", this);
            GameObject fallback = SpawnFromModels(_content, _contentRenderers, productName + (IsEsim ? " (eSIM)" : ""), 0.2f);
            fallback.transform.SetPositionAndRotation(position, rotation);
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

        // Kapak kendi merkezi etrafında dönerken yana kayar ve hafifçe havalanır (yay çizer).
        private void Apply()
        {
            float s = Mathf.SmoothStep(0f, 1f, _t);
            Transform parent = _lid.parent;
            Quaternion rot = Quaternion.AngleAxis(180f * s, _openAxisLocal);
            Vector3 upL = parent.InverseTransformDirection(transform.TransformDirection(FrontLocal)).normalized;
            float lift = Mathf.Sin(s * Mathf.PI) * liftHeightM / Mathf.Max(0.0001f, parent.lossyScale.y);
            Vector3 closedRotated = _pivotLocal + rot * (_closedPos - _pivotLocal);
            Vector3 flipped = _pivotLocal + Quaternion.AngleAxis(180f, _openAxisLocal) * (_closedPos - _pivotLocal);
            _lid.localPosition = closedRotated + (_openPos - flipped) * s + upL * lift;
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
