// ============================================================================
// Almost Original: Fake & Flip Simulator · DesignedModelLinker.cs
// Mekanik: Editör aracı: tasarlanan 3D modelleri ürün prefablarındaki gri kutuların yerine koyar,
//          collider'ı modelin gerçek boyuna göre kurar.
// Neden:   Modelciler model teslim ettikçe prefabları elle güncellemek zorunda kalmamak için.
// ============================================================================

using UnityEditor;
using UnityEngine;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Tasarlanan modelleri ürün prefab'larına bağlar: prefab'daki "Gorsel (gecici)" gri kutuyu siler,
    /// yerine modeli koyar ve collider'ı modelin gerçek boyuna göre kurar.
    /// Unity açılınca/derlenince kendiliğinden bir kez çalışır (gri kutu yoksa hiçbir şey yapmaz).
    /// Elle: menü "Almost Original/Tasarım Modellerini Prefab'lara Bağla".
    /// Yeni ürün modeli gelince Pairs listesine bir satır eklemek yeterli.
    /// </summary>
    [InitializeOnLoad]
    internal static class DesignedModelLinker
    {
        private const string GreyName = "Gorsel (gecici)";

        private static readonly (string prefab, string model)[] Pairs =
        {
            ("Assets/_Project/Prefabs/Items/URN_telefon.prefab", "Assets/_Project/Models/Items/KayisiFon18Pro.fbx"),
            ("Assets/_Project/Prefabs/Items/URN_tablet.prefab", "Assets/_Project/Models/Items/KayisiTablaAir.fbx"),
            ("Assets/_Project/Prefabs/Items/URN_akilli_saat.prefab", "Assets/_Project/Models/Items/SamsaraNebulaSaat.fbx"),
            ("Assets/_Project/Prefabs/ItemsProlog/URN_laptop.prefab", "Assets/_Project/Models/Items/KayisiDefterAir.fbx"),
            ("Assets/_Project/Prefabs/Items/URN_kulaklik.prefab", "Assets/_Project/Models/Items/KayisiCekirdek.fbx"),
            ("Assets/_Project/Prefabs/ItemsProlog/URN_konsol.prefab", "Assets/_Project/Models/Items/SoyoOyunDuragi5.fbx"),
            ("Assets/_Project/Prefabs/ItemsProlog/URN_matkap.prefab", "Assets/_Project/Models/Items/BoskoProMatkap.fbx"),
        };

        static DesignedModelLinker()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Run(false);
            };
        }

        [MenuItem("Almost Original/Tasarım Modellerini Prefab'lara Bağla", priority = 31)]
        private static void RunFromMenu() => Run(true);

        private static void Run(bool verbose)
        {
            foreach (var (prefabPath, modelPath) in Pairs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
                {
                    if (verbose) Debug.LogWarning("[Model] Prefab yok: " + prefabPath);
                    continue;
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null)
                {
                    if (verbose) Debug.LogWarning("[Model] Model yok: " + modelPath);
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    Transform grey = root.transform.Find(GreyName);
                    if (grey == null)
                    {
                        // Gri kutu yok: prefab'da başka bir tasarım modeli varsa (ör. eski eşleşme) onu yenisiyle değiştir.
                        Transform old = FindModelChild(root.transform, out GameObject oldSource);
                        if (old == null || oldSource == model)
                        {
                            if (verbose) Debug.Log("[Model] " + root.name + " zaten tasarımlı, dokunulmadı.");
                            continue;
                        }
                        Object.DestroyImmediate(old.gameObject);
                    }
                    else Object.DestroyImmediate(grey.gameObject);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;

                    // Eski collider'lar gri kutudaydı; kökte de varsa sil, modelin sınırlarından yenisini kur.
                    foreach (Collider c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
                    Bounds b = LocalBounds(root.transform);
                    var box = root.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = b.size;

                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    Debug.Log("[Model] " + root.name + ": gri kutu kaldırıldı, " + model.name + " bağlandı. Collider " + b.size.ToString("F3"));
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        // Kökün altında Models/Items'tan gelen model örneği (varsa) ve kaynağı.
        private static Transform FindModelChild(Transform root, out GameObject source)
        {
            source = null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                var src = PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject);
                if (src == null) continue;
                string path = AssetDatabase.GetAssetPath(src);
                if (path.StartsWith("Assets/_Project/Models/Items/") && path.EndsWith(".fbx")) { source = src; return c; }
            }
            return null;
        }

        // Bütün mesh'lerin kökün yerel uzayındaki sınırları.
        private static Bounds LocalBounds(Transform root)
        {
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            bool first = true;
            Bounds result = new Bounds(Vector3.zero, Vector3.zero);
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }
    }
}
