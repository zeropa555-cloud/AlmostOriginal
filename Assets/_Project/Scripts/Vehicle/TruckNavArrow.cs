// ============================================================================
// Almost Original: Fake & Flip Simulator · TruckNavArrow.cs
// Mekanik: Kamyonet yön oku: bit pazarına giden yönü, kasada ürün varsa atölyeyi gösterir.
// Neden:   Açık haritada kaybolmadan hedefe gidebilmek için.
// ============================================================================

using AlmostOriginal.Economy;
using UnityEngine;

namespace AlmostOriginal.Vehicle
{
    /// <summary>
    /// Kamyonete binince aracın üstünde yön oku: bit pazarına giden yönü gösterir.
    /// Kasada ürün varsa ok atölyeyi gösterir ("eve dön"). Hedefe yaklaşınca (arriveRadiusM) gizlenir.
    /// Bit pazarı: Inspector'dan 'marketTarget' verilirse o; verilmezse atölyeden en uzaktaki satıcı tezgâhı.
    /// Atölye: kamyonetin oyun başındaki park yeri. Ok basit küplerden kodla kurulur.
    /// Kare başına iş O(1): sadece sürerken ok döner ve mesafe yazısı değişince güncellenir.
    /// </summary>
    [RequireComponent(typeof(PickupTruck))]
    public sealed class TruckNavArrow : MonoBehaviour
    {
        [Tooltip("Bit pazarının yeri. Boşsa atölyeden en uzaktaki satıcı tezgâhı seçilir.")]
        [SerializeField] private Transform marketTarget;
        [SerializeField] private float heightM = 3.2f;
        [SerializeField] private float arriveRadiusM = 14f;
        [SerializeField] private Color marketColor = new Color(1f, 0.82f, 0.2f);
        [SerializeField] private Color homeColor = new Color(0.4f, 0.85f, 0.5f);

        private PickupTruck _truck;
        private Vector3 _home;
        private Vector3 _market;
        private bool _hasMarket;
        private Transform _arrow;
        private Renderer[] _renderers;
        private TextMesh _label;
        private int _lastMeters = -1;
        private bool _lastHome;
        private Transform _cam;

        private void Awake()
        {
            _truck = GetComponent<PickupTruck>();
            _home = transform.position;
            BuildArrow();
            _arrow.gameObject.SetActive(false);
        }

        private void Start()
        {
            // Satıcılar Start'ta kurulduğu için hedef burada bulunur.
            if (marketTarget != null)
            {
                _market = marketTarget.position;
                _hasMarket = true;
                return;
            }
            VendorStall[] stalls = FindObjectsByType<VendorStall>(FindObjectsSortMode.None);
            float best = -1f;
            for (int i = 0; i < stalls.Length; i++)
            {
                float d = (stalls[i].transform.position - _home).sqrMagnitude;
                if (d <= best) continue;
                best = d;
                _market = stalls[i].transform.position;
                _hasMarket = true;
            }
            if (!_hasMarket) Debug.LogWarning("[TruckNavArrow] Bit pazarı bulunamadı; kamyonetteki 'marketTarget' alanına bir nokta ver.", this);
        }

        private void OnDestroy()
        {
            if (_arrow != null) Destroy(_arrow.gameObject);
        }

        private void LateUpdate()
        {
            bool goHome = _truck.CargoCount > 0;
            Vector3 target = goHome ? _home : _market;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            bool show = _truck.IsDriving && (goHome || _hasMarket) && flat.magnitude > arriveRadiusM;
            if (_arrow.gameObject.activeSelf != show) _arrow.gameObject.SetActive(show);
            if (!show) return;

            if (goHome != _lastHome || _lastMeters < 0) SetColor(goHome ? homeColor : marketColor);
            _arrow.position = transform.position + Vector3.up * (heightM + Mathf.Sin(Time.time * 3f) * 0.12f);
            _arrow.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

            int meters = Mathf.RoundToInt(flat.magnitude);
            if (meters != _lastMeters || goHome != _lastHome)
            {
                _label.text = (goHome ? "Atölye  " : "Bit pazarı  ") + meters + " m";
                _lastMeters = meters;
                _lastHome = goHome;
            }
            // Yazı hep kameraya dönük dursun.
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_cam != null) _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - _cam.position, Vector3.up);
        }

        // ---------------- Ok (kodla kurulur) ----------------

        private void BuildArrow()
        {
            _arrow = new GameObject("YonOku").transform; // Araca bağlı değil: araç yatınca ok yatmasın.
            Material mat = MakeMaterial();
            Part(PrimitiveType.Cube, new Vector3(0f, 0f, -0.45f), new Vector3(0.35f, 0.18f, 1.1f), Quaternion.identity, mat);
            // Ok ucu: 45° döndürülmüş, basık bir küp (elmas) — ön yarısı uç gibi görünür.
            Part(PrimitiveType.Cube, new Vector3(0f, 0f, 0.3f), new Vector3(0.75f, 0.18f, 0.75f), Quaternion.Euler(0f, 45f, 0f), mat);
            _renderers = _arrow.GetComponentsInChildren<Renderer>();

            var labelGo = new GameObject("Mesafe");
            labelGo.transform.SetParent(_arrow, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            _label = labelGo.AddComponent<TextMesh>();
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.characterSize = 0.08f;
            _label.fontSize = 48;
            _label.color = Color.white;
        }

        private void Part(PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>()); // Ok fiziğe karışmasın.
            go.transform.SetParent(_arrow, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material MakeMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? new Material(shader) : null; // Bulunamazsa küpün varsayılan malzemesi kalır.
        }

        private void SetColor(Color c)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material m = _renderers[i].material;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                else m.color = c;
            }
        }
    }
}
