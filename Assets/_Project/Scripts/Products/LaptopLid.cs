// ============================================================================
// Almost Original: Fake & Flip Simulator · LaptopLid.cs
// Mekanik: Dizüstünün ekranı: masada [F] ile menteşeden açılır/kapanır; menteşe yeri modelden
//          bulunur.
// Neden:   Ürünlerin canlı ve incelenebilir görünmesi için; her dizüstü modeline kendiliğinden
//          eklenir.
// ============================================================================

using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Dizüstünün ekranı: masada dururken [F] ile menteşeden açılır / kapanır.
    /// Modelde "SM_Def_Kapak" (kapak) ve "SM_Def_Ekran" (ekran) olan her eşyaya kendiliğinden eklenir (kutunun içindekine değil).
    /// Menteşe yeri ve yönü modelden bulunur: tuşların olduğu taraf menteşe tarafıdır.
    /// Sıcak yol: sadece açılıp kapanırken Update, O(1), tahsis yok.
    /// </summary>
    public sealed class LaptopLid : MonoBehaviour, ISecondaryInteractable, IInspectAction
    {
        public const string LidName = "SM_Def_Kapak";
        private const string ScreenName = "SM_Def_Ekran";
        private const string BodyName = "SM_Def_Govde";
        private const string KeysName = "SM_Def_Tuslar";
        private const float OpenDeg = 110f;
        private const float Seconds = 0.45f;

        private Pickup _pickup;
        private Transform _hinge;
        private Vector3 _axis;
        private float _sign = 1f;
        private float _t, _target;
        private bool _ready;

        public bool IsOpen => _target > 0.5f;
        public string SecondaryPrompt => IsOpen ? "[F]  Ekranı kapat" : "[F]  Ekranı aç";

        public bool CanSecondary(Interactor interactor) =>
            _ready && enabled && interactor.Held == null && (_pickup == null || !_pickup.IsHeld);

        public void Secondary(Interactor interactor) => Toggle();

        // İnceleme ekranında (elde, Q) da açılıp kapanır.
        public string InspectPrompt => IsOpen ? "[F] Ekranı kapat" : "[F] Ekranı aç";
        public void InspectAction() => Toggle();

        private void Toggle() { if (_ready) _target = IsOpen ? 0f : 1f; }

        /// <summary>Eşya dizüstüyse (ve kutunun içinde değilse) bu bileşeni ekler.</summary>
        public static void AttachIfLaptop(GameObject go)
        {
            if (go == null || go.GetComponent<LaptopLid>() != null) return;
            if (go.GetComponentInParent<ProductBox>(true) != null || FindDeep(go.transform, ProductBox.LidName) != null) return;
            if (FindDeep(go.transform, LidName) == null) return;
            go.AddComponent<LaptopLid>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToScene()
        {
            foreach (Pickup p in Object.FindObjectsByType<Pickup>(FindObjectsInactive.Include))
                AttachIfLaptop(p.gameObject);
        }

        private void Awake()
        {
            _pickup = GetComponent<Pickup>();
            Transform lid = FindDeep(transform, LidName), screen = FindDeep(transform, ScreenName);
            Transform body = FindDeep(transform, BodyName), keys = FindDeep(transform, KeysName);
            if (lid == null || body == null || keys == null) { enabled = false; return; }
            Transform space = lid.parent;
            if (!LocalBounds(space, body, out Bounds bb) || !LocalBounds(space, lid, out Bounds lb) || !LocalBounds(space, keys, out Bounds kb))
            { enabled = false; return; }

            // Yukarı: gövdeden kapağa. Menteşe tarafı: gövde merkezinden tuşlara (yukarı bileşeni atılmış).
            int up = Largest(lb.center - bb.center); float upS = Mathf.Sign(lb.center[up] - bb.center[up]);
            Vector3 d = kb.center - bb.center; d[up] = 0f;
            int side = Largest(d); float sideS = Mathf.Sign(d[side]);
            int ax = 3 - up - side;
            _axis = Vector3.zero; _axis[ax] = 1f;

            Vector3 hinge = bb.center;
            hinge[side] = bb.center[side] + sideS * (bb.extents[side] - 0.004f);
            float bodyTop = upS > 0 ? bb.max[up] : bb.min[up], lidBottom = upS > 0 ? lb.min[up] : lb.max[up];
            hinge[up] = (bodyTop + lidBottom) * 0.5f;
            // Modelde menteşe işareti varsa tam yeri odur (gövde sınırına menteşe silindiri de girdiği için hesap biraz yukarıda kalır).
            Transform marker = FindDeep(transform, "Def_Mentese");
            if (marker != null) { Vector3 m = space.InverseTransformPoint(marker.position); hinge[up] = m[up]; hinge[side] = m[side]; }

            // Açılış yönü: kapağın uzak ucu yukarı kalkmalı.
            Vector3 arm = lb.center - hinge;
            _sign = (Quaternion.AngleAxis(90f, _axis) * arm)[up] * upS > 0f ? 1f : -1f;

            var pivot = new GameObject("Mentese").transform;
            pivot.SetParent(space, false);
            pivot.localPosition = hinge;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
            lid.SetParent(pivot, true);
            if (screen != null) screen.SetParent(pivot, true);
            _hinge = pivot;
            _ready = true;
        }

        private void Update()
        {
            if (!_ready || Mathf.Approximately(_t, _target)) return;
            _t = Mathf.MoveTowards(_t, _target, Time.deltaTime / Seconds);
            Apply();
        }

        // Kutuya geri konunca (eşya kapanır) ekran kapalı dursun.
        private void OnDisable()
        {
            if (!_ready) return;
            _t = _target = 0f;
            Apply();
        }

        private void Apply() =>
            _hinge.localRotation = Quaternion.AngleAxis(_sign * OpenDeg * Mathf.SmoothStep(0f, 1f, _t), _axis);

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private static int Largest(Vector3 v)
        {
            v = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            return v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2;
        }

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
    }
}
