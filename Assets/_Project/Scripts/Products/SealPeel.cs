// ============================================================================
// Almost Original: Fake & Flip Simulator · SealPeel.cs
// Mekanik: Mühür bandını gerçekten soyar: bant mesh'i dilimlere bölünür, sürükledikçe uçtan
//          kıvrılarak kalkar, kopunca atılır.
// Neden:   Basit bir animasyon yerine fiziksel hissettiren soyma; küçük ama akılda kalan bir detay.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Mühür bandını gerçekten soyar: bant mesh'i boyuna ince dilimlere bölünür, sürükledikçe uçtan başlayıp
    /// kıvrılarak kalkar ve kısalmadan kendi üstüne katlanır (yapıştığı yer menteşe gibi ilerler); kopunca bandın tamamı atılır. Arka yüzü beyaz (yapışkan taraf) görünür.
    /// Mesh'i Blender'daki şerit şeklinden kendisi çıkarır (her "basamak" 2 köşe: sol-sağ). Şekil uymazsa Ready=false.
    /// İlerleme bileşende kalır: yarıda bırakırsan bant yarı soyulmuş kalır.
    /// </summary>
    public sealed class SealPeel : MonoBehaviour
    {
        private int Steps = 32;                  // Boyuna dilim sayısı (uzun bantta ~4 mm'de bir, en fazla 128).
        private const float FoldRadiusM = 0.0016f; // Geri katlanan bandın kıvrım yarıçapı (üstte ~3 mm yukarıda durur).
        private const float LiftFrac = 0.004f;     // Yüzeyden hafif kalkma.

        public bool Ready { get; private set; }
        public float Progress { get; private set; }
        /// <summary>Bandın boyu (yerel birim, metre).</summary>
        public float Length => _len;

        private Mesh _mesh;
        private Vector3[] _c, _t, _n;   // Örnek başına: orta çizgi, teğet, dış normal (mesh yerel).
        private Vector2[] _uvL, _uvR;
        private float[] _a;             // Yay uzunluğu.
        private Vector3 _w;             // Genişlik vektörü (sol → sağ).
        private float _len;
        private Vector3[] _verts;
        private Vector3[] _norms;

        public static SealPeel For(Renderer seal, Vector3 frontWorld, Vector3 centerWorld, Vector3? grabWorld = null)
        {
            if (seal == null) return null;
            if (!seal.TryGetComponent(out SealPeel p))
            {
                p = seal.gameObject.AddComponent<SealPeel>();
                p.Build(frontWorld, centerWorld, grabWorld);
            }
            return p;
        }

        /// <summary>Soyulma oranı 0 (yapışık) – 1 (tamamen kalktı).</summary>
        public void SetProgress(float p)
        {
            if (!Ready) return;
            Progress = Mathf.Clamp01(p);
            Deform();
        }

        /// <summary>Menteşedeki dış normal (dünya): bant koparken bu yöne uçar.</summary>
        public Vector3 OutwardWorld()
        {
            if (!Ready) return transform.up;
            Sample(_n, Progress * _len, out Vector3 n);
            return transform.TransformDirection(n).normalized;
        }

        // ---------------- Kurulum ----------------

        private void Build(Vector3 frontWorld, Vector3 centerWorld, Vector3? grabWorld)
        {
            if (!TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return;
            Mesh src = mf.sharedMesh;
            if (!src.isReadable) { Debug.LogWarning("[Mühür] " + name + " mesh'i okunamıyor (Read/Write kapalı)."); return; }
            Vector3[] rawV = src.vertices;
            Vector2[] rawUv = src.uv;
            int[] rawTri = src.triangles;
            if (rawV.Length < 4 || rawUv.Length != rawV.Length) return;

            // Unity köşelerde noktaları böler (keskin kenar / UV dikişi). Önce aynı yerdekileri birleştir.
            var weldIndex = new Dictionary<Vector3Int, int>();
            var vList = new List<Vector3>();
            var weldOf = new int[rawV.Length];
            for (int i = 0; i < rawV.Length; i++)
            {
                var key = Vector3Int.RoundToInt(rawV[i] * 100000f);
                if (!weldIndex.TryGetValue(key, out int w)) { w = vList.Count; weldIndex[key] = w; vList.Add(rawV[i]); }
                weldOf[i] = w;
            }
            Vector3[] v = vList.ToArray();

            // Genişlik eksenini bul: o ekseni yok sayınca her grupta tam 2 nokta kalmalı.
            int axis = -1; Dictionary<Vector3Int, List<int>> groups = null;
            for (int k = 0; k < 3 && axis < 0; k++)
            {
                var g = new Dictionary<Vector3Int, List<int>>();
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 q = v[i]; q[k] = 0f;
                    var key = Vector3Int.RoundToInt(q * 100000f);
                    if (!g.TryGetValue(key, out var list)) g[key] = list = new List<int>(2);
                    list.Add(i);
                }
                bool ok = g.Count >= 2;
                foreach (var l in g.Values) if (l.Count != 2) { ok = false; break; }
                if (ok) { axis = k; groups = g; }
            }
            if (axis < 0) { Debug.LogWarning("[Mühür] " + name + " şerit şekli tanınmadı (" + rawV.Length + " köşe), soyulma kapalı."); return; }

            var rungs = new List<int[]>();
            var rungOf = new int[v.Length];
            var sideOf = new int[v.Length];   // 0 sol, 1 sağ
            foreach (var l in groups.Values)
            {
                int a = l[0], b = l[1];
                if (v[a][axis] > v[b][axis]) { int x = a; a = b; b = x; }
                rungOf[a] = rungOf[b] = rungs.Count;
                sideOf[a] = 0; sideOf[b] = 1;
                rungs.Add(new[] { a, b });
            }

            // Basamak komşulukları (aynı üçgendekiler) + her parçanın kendi UV'leri (köşede UV dikişi olabilir).
            var adj = new List<HashSet<int>>();
            for (int i = 0; i < rungs.Count; i++) adj.Add(new HashSet<int>());
            var segUv = new Dictionary<long, Vector2>(); // anahtar: (parça r1,r2) + basamak + taraf
            long SegKey(int r1, int r2, int rung, int side) =>
                ((long)Mathf.Min(r1, r2) * 4096 + Mathf.Max(r1, r2)) * 4096 * 2 + rung * 2 + side;
            for (int i = 0; i < rawTri.Length; i += 3)
            {
                var rs = new HashSet<int>();
                for (int x = 0; x < 3; x++) rs.Add(rungOf[weldOf[rawTri[i + x]]]);
                if (rs.Count != 2) continue;
                var arr = new List<int>(rs);
                adj[arr[0]].Add(arr[1]); adj[arr[1]].Add(arr[0]);
                for (int x = 0; x < 3; x++)
                {
                    int ri = rawTri[i + x], wv = weldOf[ri];
                    segUv[SegKey(arr[0], arr[1], rungOf[wv], sideOf[wv])] = rawUv[ri];
                }
            }
            var ends = new List<int>();
            for (int i = 0; i < rungs.Count; i++) if (adj[i].Count == 1) ends.Add(i);
            if (ends.Count != 2) { Debug.LogWarning("[Mühür] " + name + " şerit uçları bulunamadı."); return; }

            Vector3 Mid(int r) => (v[rungs[r][0]] + v[rungs[r][1]]) * 0.5f;
            Vector2 Uv(int r1, int r2, int rung, int side) =>
                segUv.TryGetValue(SegKey(r1, r2, rung, side), out Vector2 u) ? u : Vector2.zero;
            // Soyulma kutunun ön (üst) tarafındaki uçtan başlar: tutup çekilecek uç orası.
            Vector3 frontL = transform.InverseTransformDirection(frontWorld);
            int start = Vector3.Dot(Mid(ends[0]), frontL) >= Vector3.Dot(Mid(ends[1]), frontL) ? ends[0] : ends[1];
            // İki ucu da aynı yükseklikteyse (tek uzun bant) tutulan yere en yakın uçtan başla.
            if (grabWorld.HasValue && Mathf.Abs(Vector3.Dot(Mid(ends[0]) - Mid(ends[1]), frontL)) < 0.005f)
            {
                Vector3 g = transform.InverseTransformPoint(grabWorld.Value);
                start = (Mid(ends[0]) - g).sqrMagnitude <= (Mid(ends[1]) - g).sqrMagnitude ? ends[0] : ends[1];
            }
            var order = new List<int> { start };
            int prev = -1, cur = start;
            while (true)
            {
                int next = -1;
                foreach (int n in adj[cur]) if (n != prev) { next = n; break; }
                if (next < 0 || order.Contains(next)) break;
                order.Add(next); prev = cur; cur = next;
            }
            if (order.Count != rungs.Count) return;

            // Orijinal çizgi boyunca uzunluklar.
            int m = order.Count;
            var cum = new float[m];
            for (int i = 1; i < m; i++) cum[i] = cum[i - 1] + Vector3.Distance(Mid(order[i]), Mid(order[i - 1]));
            _len = cum[m - 1];
            if (_len < 1e-6f) return;
            int uniform = Mathf.Clamp(Mathf.CeilToInt(_len / 0.004f), 32, 128);
            // Örnek noktaları: eşit aralıklı + bandın köşeleri (köşe iki örneğin arasına düşerse bant köşeyi keser, kutunun içine girer).
            var arcs = new List<float>(uniform + m + 1);
            for (int i = 0; i <= uniform; i++) arcs.Add(_len * i / uniform);
            for (int k = 1; k < m - 1; k++) arcs.Add(cum[k]);
            arcs.Sort();
            for (int i = arcs.Count - 1; i > 0; i--) if (arcs[i] - arcs[i - 1] < 1e-5f) arcs.RemoveAt(i);
            Steps = arcs.Count - 1;
            _w = v[rungs[order[0]][1]] - v[rungs[order[0]][0]];
            Vector3 centerL = transform.InverseTransformPoint(centerWorld);

            int s = Steps + 1;
            _c = new Vector3[s]; _t = new Vector3[s]; _n = new Vector3[s];
            _uvL = new Vector2[s]; _uvR = new Vector2[s]; _a = new float[s];
            int seg = 0;
            for (int i = 0; i < s; i++)
            {
                float a = arcs[i];
                while (seg < m - 2 && cum[seg + 1] < a) seg++;
                float f = Mathf.InverseLerp(cum[seg], cum[seg + 1], a);
                int r0 = order[seg], r1 = order[seg + 1];
                _a[i] = a;
                _c[i] = Vector3.Lerp(Mid(r0), Mid(r1), f);
                _uvL[i] = Vector2.Lerp(Uv(r0, r1, r0, 0), Uv(r0, r1, r1, 0), f);
                _uvR[i] = Vector2.Lerp(Uv(r0, r1, r0, 1), Uv(r0, r1, r1, 1), f);
            }
            // Teğet ve dış normal (köşede iki yanın ortalaması → yumuşak dönüş).
            for (int i = 0; i < s; i++)
            {
                Vector3 t = _c[Mathf.Min(i + 1, s - 1)] - _c[Mathf.Max(i - 1, 0)];
                _t[i] = t.normalized;
                Vector3 n = Vector3.Cross(_t[i], _w).normalized;
                if (Vector3.Dot(n, _c[i] - centerL) < 0f) n = -n;
                _n[i] = n;
            }

            // Ön yüz + arka yüz (beyaz yapışkan taraf).
            Vector2 backUv = new Vector2((1800f + 3 * 130f + 60f) / 4096f, 1f - (1800f + 60f) / 4096f);
            _verts = new Vector3[s * 4];
            _norms = new Vector3[s * 4];
            var uvs = new Vector2[s * 4];
            var tris = new int[Steps * 12];
            for (int i = 0; i < s; i++)
            {
                uvs[i * 2] = _uvL[i]; uvs[i * 2 + 1] = _uvR[i];
                uvs[s * 2 + i * 2] = backUv; uvs[s * 2 + i * 2 + 1] = backUv;
            }
            int ti = 0;
            for (int i = 0; i < Steps; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                // Yön önemli değil: ilk karede normale göre çevriliyor.
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                int o = s * 2;
                tris[ti++] = o + a; tris[ti++] = o + b; tris[ti++] = o + c;
                tris[ti++] = o + b; tris[ti++] = o + d; tris[ti++] = o + c;
            }
            // Ön yüz üçgeninin sarımı dış normale bakmıyorsa ikisini yer değiştir.
            Vector3 fn = Vector3.Cross(_c[1] - _w * 0.5f - (_c[0] - _w * 0.5f), (_c[0] + _w * 0.5f) - (_c[0] - _w * 0.5f));
            if (Vector3.Dot(fn, _n[0]) < 0f)
                for (int i = 0; i < tris.Length; i += 3) { int x = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = x; }

            _mesh = new Mesh { name = src.name + "_Soyulan" };
            _mesh.MarkDynamic();
            _mesh.vertices = _verts;
            _mesh.uv = uvs;
            _mesh.triangles = tris;
            mf.sharedMesh = _mesh;
            Ready = true;
            Deform();
        }

        // ---------------- Şekil ----------------

        // Örnekler eşit aralıklı değil (köşeler eklendi): yay uzunluğunda ikili arama. O(log n).
        private void Sample(Vector3[] arr, float a, out Vector3 r)
        {
            a = Mathf.Clamp(a, 0f, _len);
            int lo = 0, hi = Steps;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (_a[mid] <= a) lo = mid; else hi = mid; }
            float span = _a[hi] - _a[lo];
            r = Vector3.Lerp(arr[lo], arr[hi], span > 1e-7f ? (a - _a[lo]) / span : 0f);
        }

        private void Deform()
        {
            int s = Steps + 1;
            float hingeA = Progress * _len;
            Sample(_c, hingeA, out Vector3 h);
            Sample(_t, hingeA, out Vector3 th); th.Normalize();
            Sample(_n, hingeA, out Vector3 nh); nh.Normalize();
            float lift = Mathf.Min(LiftFrac * _len, 0.0003f);
            Vector3 half = _w * 0.5f;

            // Yapışık kısım olduğu yerde.
            int firstStuck = s;
            for (int i = 0; i < s; i++)
            {
                if (_a[i] < hingeA) continue;
                if (firstStuck == s) firstStuck = i;
                Put(i, _c[i], _n[i]);
            }
            // Soyulan kısım kısalmaz: menteşede yarım tur kıvrılıp yapışık kısmın üstüne geri katlanır
            // (yapışkan beyaz yüz dışa döner) ve bandın yolunu izler; uç geçilince düz devam eder.
            float r = FoldRadiusM, curl = Mathf.PI * r;
            for (int i = firstStuck - 1; i >= 0; i--)
            {
                float d = hingeA - _a[i];
                if (d <= curl)
                {
                    float th0 = d / r;
                    Vector3 pc = h - th * (r * Mathf.Sin(th0)) + nh * (r * (1f - Mathf.Cos(th0)));
                    Put(i, pc + nh * lift, nh * Mathf.Cos(th0) + th * Mathf.Sin(th0));
                }
                else
                {
                    PathAt(hingeA + d - curl, out Vector3 pc, out Vector3 pn);
                    Put(i, pc + pn * (2f * r + lift), -pn);
                }
            }

            // Bandın yolu (yay uzunluğu b); bandın ucundan sonrası son teğet boyunca düz.
            void PathAt(float arc, out Vector3 pos, out Vector3 nrm)
            {
                if (arc <= _len) { Sample(_c, arc, out pos); Sample(_n, arc, out nrm); nrm.Normalize(); return; }
                pos = _c[s - 1] + _t[s - 1] * (arc - _len); nrm = _n[s - 1];
            }

            void Put(int i, Vector3 c, Vector3 n)
            {
                _verts[i * 2] = c - half; _verts[i * 2 + 1] = c + half;
                _verts[s * 2 + i * 2] = c - half - n * 0.00005f; _verts[s * 2 + i * 2 + 1] = c + half - n * 0.00005f;
                _norms[i * 2] = _norms[i * 2 + 1] = n;
                _norms[s * 2 + i * 2] = _norms[s * 2 + i * 2 + 1] = -n;
            }

            _mesh.vertices = _verts;
            _mesh.normals = _norms;
            _mesh.RecalculateBounds();
        }
    }

    /// <summary>Kopan mühür bandı: dönerek uçar, küçülür, kaybolur.</summary>
    public sealed class SealFlyAway : MonoBehaviour
    {
        private const float Seconds = 0.8f;
        private Vector3 _vel, _spinAxis, _scale0;
        private float _t;

        public static void Launch(Renderer seal, Vector3 outward, Vector3 up)
        {
            Transform src = seal.transform;
            GameObject go = Instantiate(seal.gameObject, src.position, src.rotation);
            go.name = seal.name + "_Kopan";
            go.transform.localScale = src.lossyScale;
            if (go.TryGetComponent(out SealPeel peel)) Destroy(peel);
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            if (go.TryGetComponent(out Renderer r)) r.SetPropertyBlock(null);
            var f = go.AddComponent<SealFlyAway>();
            f._vel = outward.normalized * 0.35f + up * 0.25f + Random.insideUnitSphere * 0.08f;
            f._spinAxis = Random.onUnitSphere;
            f._scale0 = go.transform.localScale;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float k = _t / Seconds;
            _vel += Vector3.down * 0.6f * Time.deltaTime;
            transform.position += _vel * Time.deltaTime;
            transform.Rotate(_spinAxis, 420f * Time.deltaTime, Space.World);
            transform.localScale = _scale0 * Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0.4f, 1f, k));
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
