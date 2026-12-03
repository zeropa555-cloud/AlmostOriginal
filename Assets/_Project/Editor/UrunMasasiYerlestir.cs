// ============================================================================
// Almost Original: Fake & Flip Simulator · UrunMasasiYerlestir.cs
// Mekanik: Bir kerelik düzenleme: ürün masasını atölyedeki boş alana koyar, tezgâhtaki kopyaları
//          siler.
// Neden:   Sahneyi elle temizlemek yerine tek seferlik güvenli bir düzenleme (Ctrl+Z ile geri
//          alınır).
// ============================================================================

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Bir kerelik düzenleme (Atolye sahnesi): ürün masasını odanın sol tarafındaki boş alana koyar ve
    /// tezgâhtaki tasarım ürünlerinin kopyalarını siler (aynıları masada duruyor). URN_ eşyalara dokunmaz.
    /// Play modundan çıkınca bir kez çalışır; Ctrl+Z ile geri alınır. Sahneyi kaydetmeyi (Ctrl+S) unutma.
    /// Elle: menü "Almost Original/Ürün Masasını Sahneye Yerleştir".
    /// </summary>
    [InitializeOnLoad]
    internal static class UrunMasasiYerlestir
    {
        private const string DoneKey = "AO_UrunMasasiYerlestir_v3";
        private const string ScenePath = "Assets/_Project/Scenes/Atolye.unity";
        private const string MasaPrefab = "Assets/_Project/Prefabs/Props/UrunMasasi.prefab";
        private static readonly Vector3 MasaPos = new Vector3(-2.6f, 0f, 0.6f);
        private static readonly string[] Designed =
        {
            "SoyoOyunDuragi5", "KayisiDefterAir", "KayisiTablaAir", "KayisiFon18Pro", "KayisiFon18Pro_eSIM",
            "SamsaraNebulaSaat", "KayisiSaat9", "KayisiCekirdek",
        };

        static UrunMasasiYerlestir()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) TryOnce(); };
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) TryOnce(); };
        }

        private static void TryOnce()
        {
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            if (Run(false)) EditorPrefs.SetBool(DoneKey, true);
        }

        [MenuItem("Almost Original/Ürün Masasını Sahneye Yerleştir", priority = 33)]
        private static void RunFromMenu() => Run(true);

        private static bool Run(bool verbose)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) { if (verbose) Debug.LogWarning("[Masa] Atolye sahnesi açık değil."); return false; }
            var masaAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MasaPrefab);
            if (masaAsset == null) { if (verbose) Debug.LogWarning("[Masa] Masa prefab'ı yok: " + MasaPrefab); return false; }

            var designedPaths = new HashSet<string>();
            foreach (string n in Designed)
            {
                designedPaths.Add("Assets/_Project/Prefabs/Items/" + n + ".prefab");
                designedPaths.Add("Assets/_Project/Prefabs/Items/" + n + "_Kutu.prefab");
            }
            designedPaths.Add("Assets/_Project/Prefabs/Items/KayisiFon18Pro_Kutu_eSIM.prefab");   // adı ters: _Kutu_eSIM

            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Ürün masasını yerleştir");

            // 1) Masa: sahnede varsa yerine taşı, yoksa ekle.
            GameObject masa = null;
            var toDelete = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                    string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    if (src == MasaPrefab) { if (masa == null) masa = go; continue; }
                    // 2) Tezgâhtaki kopyalar: masanın içindekiler hariç.
                    if (designedPaths.Contains(src) && !IsUnderMasa(go.transform)) toDelete.Add(go);
                }
            }
            if (masa == null)
            {
                masa = (GameObject)PrefabUtility.InstantiatePrefab(masaAsset, scene);
                Undo.RegisterCreatedObjectUndo(masa, "Ürün masası");
            }
            Undo.RecordObject(masa.transform, "Ürün masası");
            masa.transform.position = MasaPos;
            masa.transform.rotation = Quaternion.identity;

            foreach (GameObject go in toDelete) Undo.DestroyObjectImmediate(go);
            Undo.CollapseUndoOperations(group);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = masa;
            Debug.Log("[Masa] Ürün masası " + MasaPos + " noktasına kondu, tezgâhtan " + toDelete.Count +
                      " kopya kaldırıldı. Ctrl+S ile sahneyi kaydet (geri almak için Ctrl+Z).");
            return true;
        }

        private static bool IsUnderMasa(Transform t)
        {
            for (Transform p = t.parent; p != null; p = p.parent)
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(p.gameObject) &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(p.gameObject) == MasaPrefab) return true;
            return false;
        }
    }
}
