// ============================================================================
// Almost Original: Fake & Flip Simulator · UrunMasasiKurucu.cs
// Mekanik: Editör aracı: büyük ürün masası prefabını kurar (masa + tüm kutular arka sırada + tüm
//          ürünler ön sırada).
// Neden:   Bütün ürünleri tek bakışta görmek ve test etmek için bir vitrin masası.
// ============================================================================

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Büyük ürün masası prefab'ını kurar: masa modeli + bütün kutular (arka sıra) + bütün ürünler (ön sıra).
    /// Eşyalar boylarına göre aralıklı dizilir ve tablanın üstüne oturtulur. Prefab yoksa Unity açılınca bir kez
    /// kendiliğinden kurulur; varsa dokunulmaz (elle yaptığın ayarlar korunur).
    /// Baştan kurmak için: menü "Almost Original/Ürün Masasını Yeniden Kur" (prefab'ı siler ve yeniden dizer).
    /// </summary>
    [InitializeOnLoad]
    internal static class UrunMasasiKurucu
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Props/UrunMasasi.prefab";
        private const string ModelPath = "Assets/_Project/Models/Props/UrunMasasi.fbx";
        private const string ItemDir = "Assets/_Project/Prefabs/Items/";
        private const float TableW = 2.8f, TableD = 1.2f, TableH = 0.90f, TopT = 0.05f;
        private const float Gap = 0.08f, Margin = 0.10f;

        // Arka sıra: kutular. Ön sıra: kutusuz ürünler.
        private static readonly string[] Boxes =
        {
            "SoyoOyunDuragi5_Kutu", "KayisiDefterAir_Kutu", "KayisiTablaAir_Kutu", "KayisiFon18Pro_Kutu",
            "KayisiFon18Pro_Kutu_eSIM", "SamsaraNebulaSaat_Kutu", "KayisiSaat9_Kutu", "KayisiCekirdek_Kutu",
        };
        private static readonly string[] Products =
        {
            "SoyoOyunDuragi5", "KayisiDefterAir", "KayisiTablaAir", "KayisiFon18Pro",
            "KayisiFon18Pro_eSIM", "SamsaraNebulaSaat", "KayisiSaat9", "KayisiCekirdek",
        };

        static UrunMasasiKurucu()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
                Build();
            };
        }

        [MenuItem("Almost Original/Ürün Masasını Yeniden Kur", priority = 32)]
        private static void Rebuild()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null &&
                !EditorUtility.DisplayDialog("Ürün masası", "Masa prefab'ı silinip yeniden dizilecek. Elle yaptığın yerleşim gider. Devam?", "Evet", "Hayır"))
                return;
            AssetDatabase.DeleteAsset(PrefabPath);
            Build();
        }

        private static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { Debug.LogWarning("[Masa] Model yok: " + ModelPath); return; }

            var root = new GameObject("UrunMasasi");
            try
            {
                var table = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                table.transform.localPosition = Vector3.zero;
                table.transform.localRotation = Quaternion.identity;
                table.transform.localScale = Vector3.one;

                // Çarpışma: tabla + dört ayak (eşyalar düşmesin, oyuncu içinden geçmesin).
                AddBox(root, new Vector3(0f, TableH - TopT / 2f, 0f), new Vector3(TableW, TopT, TableD));
                float lx = TableW / 2f - 0.07f, lz = TableD / 2f - 0.07f, legH = TableH - TopT;
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        AddBox(root, new Vector3(sx * lx, legH / 2f, sz * lz), new Vector3(0.06f, legH, 0.06f));

                var items = new GameObject("Esyalar").transform;
                items.SetParent(root.transform, false);
                Row(items, Boxes, TableD / 2f - Margin, true);
                Row(items, Products, -TableD / 2f + Margin, false);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[Masa] " + PrefabPath + " kuruldu.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Bir sırayı soldan sağa diz; sığmazsa bir iç sıraya geç. back=true: sıranın arka kenarı edgeZ'de.
        private static void Row(Transform parent, string[] names, float edgeZ, bool back)
        {
            var placed = new List<(Transform t, Bounds b)>();
            foreach (string n in names)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ItemDir + n + ".prefab");
                if (asset == null) { Debug.LogWarning("[Masa] Prefab yok: " + n); continue; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                inst.transform.localPosition = Vector3.zero;
                if (!Bounds(inst.transform, out Bounds b)) b = new Bounds(Vector3.zero, Vector3.one * 0.1f);
                placed.Add((inst.transform, b));
            }
            float usable = TableW - 2f * Margin;
            int i = 0; float z = edgeZ;
            while (i < placed.Count)
            {
                // Bu sıraya sığanları seç.
                int j = i; float w = 0f, depth = 0f;
                while (j < placed.Count && (w + placed[j].b.size.x <= usable || j == i))
                {
                    w += placed[j].b.size.x + Gap; depth = Mathf.Max(depth, placed[j].b.size.z); j++;
                }
                w -= Gap;
                float x = -w / 2f;
                float rowCenter = back ? z - depth / 2f : z + depth / 2f;
                for (int k = i; k < j; k++)
                {
                    var (t, b) = placed[k];
                    t.localPosition = new Vector3(x + b.size.x / 2f - b.center.x, TableH - b.min.y + 0.002f, rowCenter - b.center.z);
                    x += b.size.x + Gap;
                }
                z = back ? z - depth - Gap : z + depth + Gap;
                i = j;
            }
        }

        private static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>(); c.center = center; c.size = size;
        }

        // Eşyanın kendi kökü (0,0,0) iken dünya sınırları.
        private static bool Bounds(Transform t, out Bounds b)
        {
            b = default; bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }
    }
}
