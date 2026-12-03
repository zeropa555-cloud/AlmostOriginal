// ============================================================================
// Almost Original: Fake & Flip Simulator · SceneBuilder.cs
// Mekanik: Editör aracı (Almost Original > Sahneyi Kur - Güncelle): atölye sahnesini kurar ve yeni
//          içerikleri ekler; sadece eksik olanı ekler.
// Neden:   Takımda herkes aynı sahneyle çalışsın ve elle yapılan düzenlemeler korunsun diye.
// ============================================================================

using System.Collections.Generic;
using System.IO;
using System.Text;
using AlmostOriginal.Day;
using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Inventory;
using AlmostOriginal.Market;
using AlmostOriginal.Menu;
using AlmostOriginal.Player;
using AlmostOriginal.Products;
using AlmostOriginal.Repair;
using AlmostOriginal.Shop;
using AlmostOriginal.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Tek tıkla atölye sahnesini kurar ve yeni eklenen içerikleri sahneye koyar.
    /// Menü: Almost Original > Sahneyi Kur - Güncelle
    ///
    /// Kurallar:
    /// - Sadece EKSİK olanı ekler. Var olan nesneleri silmez, taşımaz, ayarını değiştirmez;
    ///   yani elle yaptığın düzenlemeler korunur. İstediğin kadar tekrar basabilirsin.
    /// - Models/Items içine atılan .fbx/.obj -> otomatik "alınabilir eşya" prefab'ı olur ve tezgâha konur.
    /// - Models/Props içine atılan .fbx/.obj -> otomatik sabit dekor prefab'ı olur ve "Yeni Eklenenler" sırasına konur.
    /// - Prefabs/Items ve Prefabs/Props içine elle koyduğun prefab'lar da aynı şekilde sahneye eklenir.
    /// Soğuk yol (sadece editörde, butona basınca): performans kuralları gevşek.
    /// </summary>
    public static class SceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/Atolye.unity";
        private const string MaterialsDir = Root + "/Materials/Greybox";
        private const string ItemModelsDir = Root + "/Models/Items";
        private const string PropModelsDir = Root + "/Models/Props";
        private const string ItemPrefabsDir = Root + "/Prefabs/Items";
        private const string PropPrefabsDir = Root + "/Prefabs/Props";

        private const string EnvGroup = "--- ORTAM ---";
        private const string PlayerName = "Oyuncu";
        private const string ItemsGroup = "--- ESYALAR ---";
        private const string PropsGroup = "--- YENI EKLENENLER (yerini sen ayarla) ---";
        private const string UiName = "UI";
        private const string TestPrefix = "Test_";

        // Oda ölçüleri (metre). 1 birim = 1 metre.
        private const float RoomWidthM = 12f;
        private const float RoomDepthM = 10f;
        private const float WallHeightM = 3f;
        private const float WallThicknessM = 0.2f;
        private const float DoorWidthM = 1.2f;
        private const float BenchHeightM = 0.9f;
        private static readonly Vector3 BenchPosition = new Vector3(0f, 0f, 3.6f);
        private static readonly Vector3 BenchSizeM = new Vector3(2.4f, BenchHeightM, 0.8f);
        private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -2.5f);

        private static readonly StringBuilder Report = new StringBuilder();

        [MenuItem("Almost Original/Sahneyi Kur - Güncelle", priority = 0)]
        public static void BuildOrUpdate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Almost Original", "Önce Play modundan çık, sonra tekrar bas. Play'deyken yapılan değişiklikler kaydedilmez.", "Tamam");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Report.Clear();
            EnsureLayer(HeldItemOverlay.LayerName);
            EnsureFolders();
            Scene scene = OpenOrCreateScene();

            Dictionary<string, Material> mats = EnsureMaterials();
            EnsureEnvironment(mats);
            EnsurePlayer();
            EnsureUi();
            EnsureStorageZones();
            EnsureInventoryPanel();
            EnsureWallet();
            EnsureMoneyHud();
            EnsureVendor(mats);
            EnsureRepair(mats);
            EnsureFakeProduction();
            EnsureInspection();
            EnsureDismantle();
            EnsurePatch();
            EnsureMarket(mats);
            EnsureReputation();
            EnsureDay(mats);
            EnsurePhone();
            EnsureMenu();
            EnsureShop(mats);
            EnsureOutdoor(mats);
            EnsureTruck();
            EnsureFleaMarket(mats);

            RemoveTestItemsIfProductsExist();
            ImportModelsAsPrefabs(ItemModelsDir, ItemPrefabsDir, isItem: true);
            ImportModelsAsPrefabs(PropModelsDir, PropPrefabsDir, isItem: false);
            if (AssetDatabase.FindAssets("t:Prefab", new[] { ItemPrefabsDir }).Length == 0)
            {
                CreateTestItems(mats);
            }
            PlaceNewPrefabs(ItemPrefabsDir, ItemsGroup, isItem: true);
            HideUndesignedItems();
            PlaceNewPrefabs(PropPrefabsDir, PropsGroup, isItem: false);

            EnsureInBuildSettings();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            string summary = Report.Length == 0 ? "Her şey zaten yerinde, yeni bir şey eklenmedi." : Report.ToString();
            Debug.Log("[SceneBuilder] Bitti.\n" + summary);
            EditorUtility.DisplayDialog("Almost Original", summary, "Tamam");
        }

        // Tasarım denerken gri kutu ürünleri (ProductInstance olan, URN_ ile başlayan eşyalar) gizle / geri göster.
        // Silmek yerine kapatır: "Sahneyi Kur" bunları yeniden eklemez, öğretici için tekrar açılabilir.
        [MenuItem("Almost Original/Gri Kutu Eşyaları Gizle - Göster", priority = 30)]
        public static void ToggleGreyboxItems()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Almost Original", "Önce Play'den çık.", "Tamam");
                return;
            }
            GameObject group = GameObject.Find(ItemsGroup);
            if (group == null)
            {
                EditorUtility.DisplayDialog("Almost Original", "Sahnede '" + ItemsGroup + "' grubu yok.", "Tamam");
                return;
            }
            var targets = new List<GameObject>();
            foreach (Transform child in group.transform)
            {
                if (child.GetComponent<ProductInstance>() != null || child.name.StartsWith("URN_")) targets.Add(child.gameObject);
            }
            if (targets.Count == 0)
            {
                EditorUtility.DisplayDialog("Almost Original", "Gizlenecek gri kutu ürün bulunamadı.", "Tamam");
                return;
            }
            bool anyActive = false;
            foreach (GameObject go in targets) if (go.activeSelf) { anyActive = true; break; }
            foreach (GameObject go in targets)
            {
                Undo.RecordObject(go, "Gri kutu eşyaları");
                go.SetActive(!anyActive);
            }
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            string msg = anyActive
                ? targets.Count + " gri kutu ürün gizlendi. Sadece tasarlanan eşyalar görünüyor.\nNot: öğretici (tamir, satış) bu ürünlere bağlı; oyun testi için tekrar göster."
                : targets.Count + " gri kutu ürün tekrar gösterildi.";
            Debug.Log("[SceneBuilder] " + msg);
            EditorUtility.DisplayDialog("Almost Original", msg, "Tamam");
        }

        [MenuItem("Almost Original/Klasörleri Göster", priority = 20)]
        public static void RevealFolders()
        {
            EnsureFolders();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(Root + "/Models");
        }

        // ---------------- Katman ----------------

        private static void EnsureLayer(string layerName)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets.Length == 0)
            {
                Debug.LogError("[SceneBuilder] TagManager okunamadı; katman eklenemedi.");
                return;
            }
            var tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = 0; i < layers.arraySize; i++)
            {
                if (layers.GetArrayElementAtIndex(i).stringValue == layerName) return;
            }
            for (int i = 8; i < layers.arraySize; i++) // 0-7 Unity'nin kendi katmanları.
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                slot.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                Report.AppendLine($"+ Katman: {layerName} ({i})");
                return;
            }
            Debug.LogError("[SceneBuilder] Boş katman kalmadı; " + layerName + " eklenemedi.");
        }

        // ---------------- Klasör ve sahne ----------------

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                Root, Root + "/Scenes", Root + "/Scripts", Root + "/Materials", MaterialsDir,
                Root + "/Models", ItemModelsDir, PropModelsDir, Root + "/Prefabs", ItemPrefabsDir, PropPrefabsDir,
                Root + "/Audio", Root + "/Textures",
            };
            foreach (string dir in dirs)
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
                Report.AppendLine("+ Klasör: " + dir);
            }
        }

        private static Scene OpenOrCreateScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path == ScenePath) return active;

            if (File.Exists(ScenePath))
            {
                return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject defaultCamera = GameObject.Find("Main Camera");
            if (defaultCamera != null) Object.DestroyImmediate(defaultCamera); // Oyuncunun kamerası kullanılacak.
            EditorSceneManager.SaveScene(scene, ScenePath);
            Report.AppendLine("+ Sahne: " + ScenePath);
            return scene;
        }

        private static void EnsureInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath) return;
            }
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Report.AppendLine("+ Build Settings'e eklendi");
        }

        // ---------------- Malzemeler (geçici gri kutu paleti) ----------------

        private static Dictionary<string, Material> EnsureMaterials()
        {
            var mats = new Dictionary<string, Material>
            {
                ["Zemin"] = EnsureMaterial("MAT_Grey_Zemin", new Color(0.42f, 0.42f, 0.44f)),
                ["Duvar"] = EnsureMaterial("MAT_Grey_Duvar", new Color(0.72f, 0.71f, 0.68f)),
                ["Mobilya"] = EnsureMaterial("MAT_Grey_Mobilya", new Color(0.55f, 0.47f, 0.38f)),
                ["Esya"] = EnsureMaterial("MAT_Grey_Esya", new Color(0.95f, 0.55f, 0.18f)),
            };
            return mats;
        }

        private static Material EnsureMaterial(string name, Color color)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[SceneBuilder] URP Lit shader bulunamadı; malzeme pembe görünebilir.");
                shader = Shader.Find("Standard");
            }
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            AssetDatabase.CreateAsset(mat, path);
            Report.AppendLine("+ Malzeme: " + name);
            return mat;
        }

        // ---------------- Ortam (gri kutu atölye) ----------------

        private static void EnsureEnvironment(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            float halfW = RoomWidthM * 0.5f;
            float halfD = RoomDepthM * 0.5f;
            float wallY = WallHeightM * 0.5f;

            EnsureBox(env, "Zemin", new Vector3(0f, -0.05f, 0f), new Vector3(RoomWidthM, 0.1f, RoomDepthM), m["Zemin"]);
            EnsureBox(env, "Duvar_Kuzey", new Vector3(0f, wallY, halfD), new Vector3(RoomWidthM, WallHeightM, WallThicknessM), m["Duvar"]);
            EnsureBox(env, "Duvar_Dogu", new Vector3(halfW, wallY, 0f), new Vector3(WallThicknessM, WallHeightM, RoomDepthM), m["Duvar"]);
            EnsureBox(env, "Duvar_Bati", new Vector3(-halfW, wallY, 0f), new Vector3(WallThicknessM, WallHeightM, RoomDepthM), m["Duvar"]);

            // Güney duvarı: ortada kapı boşluğu.
            float sideW = (RoomWidthM - DoorWidthM) * 0.5f;
            float sideX = DoorWidthM * 0.5f + sideW * 0.5f;
            EnsureBox(env, "Duvar_Guney_Sol", new Vector3(-sideX, wallY, -halfD), new Vector3(sideW, WallHeightM, WallThicknessM), m["Duvar"]);
            EnsureBox(env, "Duvar_Guney_Sag", new Vector3(sideX, wallY, -halfD), new Vector3(sideW, WallHeightM, WallThicknessM), m["Duvar"]);
            EnsureBox(env, "Kapi_Ust", new Vector3(0f, 2.55f, -halfD), new Vector3(DoorWidthM, 0.9f, WallThicknessM), m["Duvar"]);

            EnsureBox(env, "Tezgah", BenchPosition + Vector3.up * (BenchHeightM * 0.5f), BenchSizeM, m["Mobilya"]);
            EnsureShelf(env, "Raf_1", new Vector3(-halfW + 0.35f, 0f, 1.5f), m["Mobilya"]);
            EnsureShelf(env, "Raf_2", new Vector3(-halfW + 0.35f, 0f, -1f), m["Mobilya"]);
        }

        private static void EnsureShelf(Transform parent, string name, Vector3 basePos, Material mat)
        {
            if (parent.Find(name) != null) return;
            var shelf = new GameObject(name);
            shelf.transform.SetParent(parent, false);
            shelf.transform.localPosition = basePos;
            shelf.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // Önü odanın içine baksın.

            const float width = 1.4f, height = 2f, depth = 0.45f, board = 0.04f;
            EnsureBox(shelf.transform, "Yan_Sol", new Vector3(-width * 0.5f, height * 0.5f, 0f), new Vector3(board, height, depth), mat);
            EnsureBox(shelf.transform, "Yan_Sag", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(board, height, depth), mat);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.1f + i * 0.6f;
                EnsureBox(shelf.transform, "Kat_" + (i + 1), new Vector3(0f, y, 0f), new Vector3(width, board, depth), mat);
            }
            Report.AppendLine("+ Raf: " + name);
        }

        private static void EnsureBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            if (parent.Find(name) != null) return;
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            if (parent.name == EnvGroup) Report.AppendLine("+ Ortam: " + name);
        }

        private static Transform EnsureGroup(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go != null) return go.transform;
            go = new GameObject(name);
            Report.AppendLine("+ Grup: " + name);
            return go.transform;
        }

        // ---------------- Oyuncu ----------------

        private static void EnsurePlayer()
        {
            if (GameObject.Find(PlayerName) != null) return;

            var player = new GameObject(PlayerName);
            player.transform.position = PlayerSpawn;
            var cc = player.AddComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;

            var cameraRoot = new GameObject("KameraKoku").transform;
            cameraRoot.SetParent(player.transform, false);
            cameraRoot.localPosition = new Vector3(0f, 1.65f, 0f);

            var camGo = new GameObject("OyuncuKamerasi");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(cameraRoot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            var hold = new GameObject("TutmaNoktasi").transform;
            hold.SetParent(camGo.transform, false);
            hold.localPosition = new Vector3(0.15f, -0.2f, 0.75f);

            var controller = player.AddComponent<FirstPersonController>();
            SetRef(controller, "cameraRoot", cameraRoot);

            var interactor = player.AddComponent<Interactor>();
            SetRef(interactor, "viewCamera", cam);
            SetRef(interactor, "holdPoint", hold);

            Report.AppendLine("+ Oyuncu (kamera, hareket, etkileşim)");
        }

        // ---------------- Arayüz ----------------

        private static void EnsureUi()
        {
            if (GameObject.Find(UiName) != null) return;

            var canvasGo = new GameObject(UiName, typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var crossGo = new GameObject("Nisangah", typeof(RectTransform));
            crossGo.transform.SetParent(canvasGo.transform, false);
            var crossRt = (RectTransform)crossGo.transform;
            crossRt.sizeDelta = new Vector2(6f, 6f);
            var crosshair = crossGo.AddComponent<Image>();
            crosshair.raycastTarget = false;

            var labelGo = new GameObject("EtkilesimYazisi", typeof(RectTransform));
            labelGo.transform.SetParent(canvasGo.transform, false);
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchoredPosition = new Vector2(0f, -70f);
            labelRt.sizeDelta = new Vector2(800f, 50f);
            var label = labelGo.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 30;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            var prompt = canvasGo.AddComponent<InteractionPromptUI>();
            SetRef(prompt, "label", label);
            SetRef(prompt, "crosshair", crosshair);

            Report.AppendLine("+ Arayüz (nişangâh, etkileşim yazısı)");
        }

        // ---------------- Tamir ----------------

        // Ayrı bir tamir tezgâhı (kuzey-batı köşede, rafların yanında): üstünde tamir alanı, arkasında alet panosu.
        // Bozuk ürün bu tezgâhtayken [F] Tamir et açılır. Arayüze de tamir mini oyunu eklenir.
        private static readonly Vector3 RepairBenchPosition = new Vector3(-3.6f, 0f, 4.2f);
        private static readonly Vector3 RepairBenchSizeM = new Vector3(1.6f, 0.95f, 0.75f);

        private static void EnsureRepair(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            Transform bench = env.Find("Tamir_Tezgahi");
            if (bench == null)
            {
                var benchGo = new GameObject("Tamir_Tezgahi");
                benchGo.transform.SetParent(env, false);
                benchGo.transform.localPosition = RepairBenchPosition;
                bench = benchGo.transform;

                Material dark = EnsureMaterial("MAT_Grey_Tamir", new Color(0.30f, 0.36f, 0.34f));
                float h = RepairBenchSizeM.y;
                EnsureBox(bench, "Govde", new Vector3(0f, h * 0.5f, 0f), RepairBenchSizeM, dark);
                EnsureBox(bench, "Mengene", new Vector3(0.62f, h + 0.06f, 0.2f), new Vector3(0.18f, 0.12f, 0.14f), m["Mobilya"]);
                EnsureBox(bench, "Alet_Panosu", new Vector3(0f, 1.55f, 0.36f), new Vector3(1.5f, 0.9f, 0.03f), m["Mobilya"]);
                EnsureBox(bench, "Lamba", new Vector3(-0.6f, h + 0.25f, 0.25f), new Vector3(0.06f, 0.5f, 0.06f), dark);
                Report.AppendLine("+ Tamir tezgâhı (kuzey-batı köşe)");
            }

            // Tamir alanı tamir tezgâhının üstünde olmalı. Eski sürümde büyük tezgâhtaydı: oradan buraya taşınır.
            Transform zone = env.Find("TamirAlani");
            if (zone != null && zone.parent != bench)
            {
                Object.DestroyImmediate(zone.gameObject);
                zone = null;
                Report.AppendLine("- Eski tamir alanı (büyük tezgâh) kaldırıldı");
            }
            if (bench.Find("TamirAlani") == null)
            {
                var zoneGo = new GameObject("TamirAlani");
                zoneGo.transform.SetParent(bench, false);
                zoneGo.transform.localPosition = new Vector3(0f, RepairBenchSizeM.y + 0.3f, 0f);
                var box = zoneGo.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(RepairBenchSizeM.x, 0.6f, RepairBenchSizeM.z);
                zoneGo.AddComponent<RepairBenchZone>();
                Report.AppendLine("+ Tamir alanı (tamir tezgâhının üstü)");
            }

            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Tamir") != null) return;
            var go = new GameObject("Tamir", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<RepairMinigame>();
            Report.AppendLine("+ Tamir mini oyunu ([F] Tamir et)");
        }

        // Tamir tezgâhının alet panosuna çakma üretim noktası ([E] Çakma üret) ve arayüze çakma üretim ekranı.
        private static void EnsureFakeProduction()
        {
            Transform env = EnsureGroup(EnvGroup);
            Transform bench = env.Find("Tamir_Tezgahi");
            if (bench == null) return;

            Transform spawn = bench.Find("UretimNoktasi");
            if (spawn == null)
            {
                spawn = new GameObject("UretimNoktasi").transform;
                spawn.SetParent(bench, false);
                spawn.localPosition = new Vector3(0.1f, RepairBenchSizeM.y + 0.01f, -0.1f);
                Report.AppendLine("+ Çakma üretim noktası (tamir tezgâhının üstü)");
            }

            Transform board = bench.Find("Alet_Panosu");
            if (board != null && board.GetComponent<FakeProductionStation>() == null)
            {
                var station = board.gameObject.AddComponent<FakeProductionStation>();
                SetRef(station, "spawnPoint", spawn);
                Report.AppendLine("+ Alet panosu: [E] Çakma üret");
            }

            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Cakma") != null) return;
            var go = new GameObject("Cakma", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var minigame = go.AddComponent<FakeMinigame>();

            var catalog = new List<ProductData>();
            foreach (string guid in AssetDatabase.FindAssets("t:ProductData", new[] { Root + "/Data/Products" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ProductData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null && data.CanBeFaked && data.Prefab != null) catalog.Add(data);
            }
            var so = new SerializedObject(minigame);
            SerializedProperty prop = so.FindProperty("catalog");
            prop.arraySize = catalog.Count;
            for (int i = 0; i < catalog.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = catalog[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            Report.AppendLine($"+ Çakma üretim ekranı ({catalog.Count} ürün)");
        }

        // Arayüze yoklama ekranı: ürünlere "[F] Yokla" eylemini kendisi ekler.
        private static void EnsureInspection()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Yoklama") != null) return;
            var go = new GameObject("Yoklama", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<InspectMinigame>();
            Report.AppendLine("+ Yoklama ekranı ([F] Yokla: orijinal mi sahte mi?)");
        }

        // Arayüze söküm ekranı: hurda/sahte ürünlere "[F] Sök" eylemini kendisi ekler.
        private static void EnsureDismantle()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Sokum") != null) return;
            var go = new GameObject("Sokum", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<DismantleMinigame>();
            Report.AppendLine("+ Söküm ekranı ([F] Sök: hurda ve sahte ürünler parçalarına ayrılır)");
        }

        // Bilgisayar masası (kuzeydoğu köşe) + ekran ([E] online ilanlar) ve arayüze ilan ekranı.
        private static readonly Vector3 ComputerDeskPosition = new Vector3(3.6f, 0f, 4.25f);

        private static void EnsureMarket(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            Transform desk = env.Find("Bilgisayar_Masasi");
            if (desk == null)
            {
                var deskGo = new GameObject("Bilgisayar_Masasi");
                desk = deskGo.transform;
                desk.SetParent(env, false);
                desk.localPosition = ComputerDeskPosition;
                Material screen = EnsureMaterial("MAT_Grey_Ekran", new Color(0.12f, 0.14f, 0.18f));
                EnsureBox(desk, "Masa", new Vector3(0f, 0.375f, 0f), new Vector3(1.2f, 0.75f, 0.65f), m["Mobilya"]);
                EnsureBox(desk, "Ekran", new Vector3(0f, 1.0f, 0.15f), new Vector3(0.6f, 0.38f, 0.04f), screen);
                EnsureBox(desk, "Ekran_Ayak", new Vector3(0f, 0.8f, 0.18f), new Vector3(0.06f, 0.1f, 0.06f), screen);
                EnsureBox(desk, "Klavye", new Vector3(0f, 0.765f, -0.1f), new Vector3(0.45f, 0.03f, 0.15f), screen);
                Report.AppendLine("+ Bilgisayar masası (online ilanlar)");
            }
            Transform monitor = desk.Find("Ekran");
            if (monitor != null && monitor.GetComponent<MarketComputer>() == null)
            {
                monitor.gameObject.AddComponent<MarketComputer>();
                Report.AppendLine("+ Ekran: [E] Bilgisayar: online ilanlar");
            }

            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Ilanlar") != null) return;
            var go = new GameObject("Ilanlar", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<Marketplace>();
            Report.AppendLine("+ İlan ekranı (ilana koy, alıcı teklifi, pazarlık)");
        }

        // Arayüze yama tamiri ekranı: kumaş/deri ürünlerde [F] Tamir et buraya yönlenir.
        private static void EnsurePatch()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Yama") != null) return;
            var go = new GameObject("Yama", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<PatchMinigame>();
            Report.AppendLine("+ Yama tamiri ekranı (giyim: yırtığı bul, yamala)");
        }

        // Arayüze şüphe/ün göstergesi ve denetim olayı.
        private static void EnsureReputation()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Sohret") != null) return;
            var go = new GameObject("Sohret", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<Reputation>();
            Report.AppendLine("+ Şüphe ve ün göstergesi, denetim olayı");
        }

        // Gün döngüsü: sol üstte saat, kapının yanında kepenk düğmesi ([E] dükkânı kapat), gün sonu özeti.
        private static void EnsureDay(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            if (env.Find("Kepenk_Dugmesi") == null)
            {
                Material red = EnsureMaterial("MAT_Grey_Kepenk", new Color(0.7f, 0.2f, 0.18f));
                float z = -RoomDepthM * 0.5f + WallThicknessM * 0.5f + 0.04f;
                EnsureBox(env, "Kepenk_Dugmesi", new Vector3(DoorWidthM * 0.5f + 0.35f, 1.25f, z), new Vector3(0.18f, 0.26f, 0.06f), red);
                env.Find("Kepenk_Dugmesi").gameObject.AddComponent<ShopShutter>();
            }

            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Gun") != null) return;
            var go = new GameObject("Gun", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<DayCycle>();
            Report.AppendLine("+ Gün döngüsü (saat, kepenk düğmesi, gün sonu özeti)");
        }

        // ---------------- Dış alan: yol, bit pazarı yeri, kamyonet ----------------

        private const float RoadLengthM = 175f;
        private static readonly Vector3 TruckPosition = new Vector3(4f, 0.1f, -9f);

        // Kapının önünden güneye uzanan yol, iki yanında gri kutu binalar, sonunda bit pazarı alanı (şimdilik boş).
        private static void EnsureOutdoor(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            if (env.Find("Dis_Alan") != null) return;
            var outdoor = new GameObject("Dis_Alan").transform;
            outdoor.SetParent(env, false);

            Material ground = EnsureMaterial("MAT_Grey_DisZemin", new Color(0.42f, 0.47f, 0.38f));
            Material road = EnsureMaterial("MAT_Grey_Yol", new Color(0.2f, 0.2f, 0.22f));
            Material line = EnsureMaterial("MAT_Grey_YolCizgi", new Color(0.9f, 0.85f, 0.6f));
            Material building = EnsureMaterial("MAT_Grey_Bina", new Color(0.62f, 0.6f, 0.57f));
            Material plaza = EnsureMaterial("MAT_Grey_Pazar", new Color(0.55f, 0.5f, 0.42f));

            float halfD = RoomDepthM * 0.5f;
            float groundLen = RoadLengthM + 30f;
            EnsureBox(outdoor, "Zemin", new Vector3(0f, -0.05f, -halfD - groundLen * 0.5f), new Vector3(60f, 0.1f, groundLen), ground);
            EnsureBox(outdoor, "Kapi_Yolu", new Vector3(0f, 0.006f, -halfD - 3.5f), new Vector3(3f, 0.012f, 7f), road);
            float roadStart = -halfD - 7f;
            EnsureBox(outdoor, "Yol", new Vector3(0f, 0.008f, roadStart - RoadLengthM * 0.5f), new Vector3(7f, 0.016f, RoadLengthM), road);
            for (int i = 0; i < 17; i++)
                EnsureBox(outdoor, "Serit_" + i, new Vector3(0f, 0.018f, roadStart - 5f - i * 10f), new Vector3(0.15f, 0.005f, 4f), line);

            // Yol kenarı binalar (yön bulmak için). Sabit liste: her kurulumda aynı.
            float[] heights = { 6f, 9f, 5f, 12f, 7f, 8f, 10f, 6f };
            for (int i = 0; i < heights.Length; i++)
            {
                float z = roadStart - 15f - i * 20f;
                EnsureBox(outdoor, "Bina_Sol_" + i, new Vector3(-13f, heights[i] * 0.5f, z), new Vector3(10f, heights[i], 12f), building);
                float h2 = heights[(i + 3) % heights.Length];
                EnsureBox(outdoor, "Bina_Sag_" + i, new Vector3(13f, h2 * 0.5f, z - 6f), new Vector3(10f, h2, 12f), building);
            }

            // Bit pazarı alanı (16. madde: tezgâhlar buraya gelecek) ve dış sınır duvarları.
            float plazaZ = roadStart - RoadLengthM - 10f;
            EnsureBox(outdoor, "Bit_Pazari_Alani", new Vector3(0f, 0.01f, plazaZ), new Vector3(30f, 0.02f, 22f), plaza);
            EnsureBox(outdoor, "Tabela_Bit_Pazari", new Vector3(0f, 2.5f, plazaZ + 11f), new Vector3(6f, 1.2f, 0.2f), line);
            EnsureBox(outdoor, "Sinir_Bati", new Vector3(-29f, 1f, -halfD - groundLen * 0.5f), new Vector3(1f, 2f, groundLen), building);
            EnsureBox(outdoor, "Sinir_Dogu", new Vector3(29f, 1f, -halfD - groundLen * 0.5f), new Vector3(1f, 2f, groundLen), building);
            EnsureBox(outdoor, "Sinir_Guney", new Vector3(0f, 1f, -halfD - groundLen), new Vector3(60f, 2f, 1f), building);
            Report.AppendLine("+ Dış alan: yol (" + RoadLengthM + " m), binalar, bit pazarı alanı");
        }

        // Kamyonet: kabin + açık kasa, gri kutular. Hareketli olduğu için statik işaretlenmez.
        private static void EnsureTruck()
        {
            Transform env = EnsureGroup(EnvGroup);
            if (env.Find("Kamyonet") != null) return;
            var truckGo = new GameObject("Kamyonet");
            Transform truck = truckGo.transform;
            truck.SetParent(env, false);
            truck.localPosition = TruckPosition;
            truck.localRotation = Quaternion.Euler(0f, 180f, 0f); // Yola (güneye) baksın.

            Material paint = EnsureMaterial("MAT_Grey_Kamyonet", new Color(0.25f, 0.45f, 0.65f));
            Material dark = EnsureMaterial("MAT_Grey_Teker", new Color(0.1f, 0.1f, 0.1f));
            Material glass = EnsureMaterial("MAT_Grey_Cam", new Color(0.55f, 0.7f, 0.8f));

            TruckPart(truck, "Sasi", new Vector3(0f, 0.45f, 0f), new Vector3(2f, 0.5f, 4.8f), paint, true);
            TruckPart(truck, "Kabin", new Vector3(0f, 1.25f, 1.25f), new Vector3(1.9f, 1.1f, 1.7f), paint, true);
            TruckPart(truck, "On_Cam", new Vector3(0f, 1.4f, 2.11f), new Vector3(1.7f, 0.6f, 0.03f), glass, false);
            TruckPart(truck, "Kasa_Taban", new Vector3(0f, 0.75f, -1.2f), new Vector3(1.9f, 0.1f, 2.3f), paint, true);
            TruckPart(truck, "Kasa_Sol", new Vector3(-0.92f, 1.0f, -1.2f), new Vector3(0.06f, 0.45f, 2.3f), paint, true);
            TruckPart(truck, "Kasa_Sag", new Vector3(0.92f, 1.0f, -1.2f), new Vector3(0.06f, 0.45f, 2.3f), paint, true);
            TruckPart(truck, "Kasa_Arka", new Vector3(0f, 1.0f, -2.32f), new Vector3(1.9f, 0.45f, 0.06f), paint, true);
            TruckPart(truck, "Kasa_On", new Vector3(0f, 1.0f, -0.08f), new Vector3(1.9f, 0.45f, 0.06f), paint, true);
            float[] wx = { -1f, 1f }, wz = { 1.5f, -1.5f };
            foreach (float x in wx)
                foreach (float z in wz)
                {
                    GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name = "Teker";
                    Object.DestroyImmediate(wheel.GetComponent<Collider>());
                    wheel.transform.SetParent(truck, false);
                    wheel.transform.localPosition = new Vector3(x, 0.38f, z);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheel.transform.localScale = new Vector3(0.76f, 0.15f, 0.76f);
                    wheel.GetComponent<MeshRenderer>().sharedMaterial = dark;
                }

            var camPoint = new GameObject("KameraNoktasi").transform;
            camPoint.SetParent(truck, false);
            camPoint.localPosition = new Vector3(0f, 3.4f, -7.5f);
            camPoint.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var exitPoint = new GameObject("InisNoktasi").transform;
            exitPoint.SetParent(truck, false);
            exitPoint.localPosition = new Vector3(-2.1f, 0.1f, 1.2f);

            var rb = truckGo.AddComponent<Rigidbody>();
            rb.mass = 1200f;
            var controller = truckGo.AddComponent<PickupTruck>();
            SetRef(controller, "cameraPoint", camPoint);
            SetRef(controller, "exitPoint", exitPoint);
            Report.AppendLine("+ Kamyonet (kapının önünde): [E] bin, WASD sür, kasaya ürün koy");
        }

        private static void TruckPart(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(box.GetComponent<Collider>());
        }

        // ---------------- Bit pazarı ----------------

        // Yolun sonundaki alana 4 satıcı tezgâhı (elektronikçi, giyimci, ev eşyacı, hurdacı). Atölyedeki geçici satıcı masası
        // buraya taşınır (tasarım: ürün almak için arabayla bit pazarına gidilir).
        private static void EnsureFleaMarket(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            Transform outdoor = env.Find("Dis_Alan");
            if (outdoor == null || outdoor.Find("Bit_Pazari") != null) return;
            var market = new GameObject("Bit_Pazari").transform;
            market.SetParent(outdoor, false);
            float plazaZ = -RoomDepthM * 0.5f - 7f - RoadLengthM - 10f;
            market.localPosition = new Vector3(0f, 0f, plazaZ);

            Material red = EnsureMaterial("MAT_Grey_Tente_Kirmizi", new Color(0.75f, 0.25f, 0.2f));
            Material blue = EnsureMaterial("MAT_Grey_Tente_Mavi", new Color(0.2f, 0.4f, 0.7f));
            Material green = EnsureMaterial("MAT_Grey_Tente_Yesil", new Color(0.25f, 0.55f, 0.3f));
            Material yellow = EnsureMaterial("MAT_Grey_Tente_Sari", new Color(0.85f, 0.7f, 0.2f));

            CreateStall(market, "Satici_Elektronikci", new Vector3(10f, 0f, 4f), 0f, m["Mobilya"], blue, ProductCategory.Elektronik, false, 1.15f);
            CreateStall(market, "Satici_Giyimci", new Vector3(10f, 0f, -5f), 0f, m["Mobilya"], red, ProductCategory.Giyim, false, 1.15f);
            CreateStall(market, "Satici_EvEsyaci", new Vector3(-10f, 0f, 4f), 180f, m["Mobilya"], green, ProductCategory.EvEsyasi, false, 1.15f);
            CreateStall(market, "Satici_Hurdaci", new Vector3(-10f, 0f, -5f), 180f, m["Mobilya"], yellow, ProductCategory.Elektronik, true, 0.95f);

            Transform oldVendor = env.Find("Satici");
            if (oldVendor != null)
            {
                Object.DestroyImmediate(oldVendor.gameObject);
                Report.AppendLine("- Atölyedeki geçici satıcı masası kaldırıldı (bit pazarına taşındı)");
            }
            Report.AppendLine("+ Bit pazarı: 4 satıcı tezgâhı (elektronik, giyim, ev eşyası, hurdacı)");
        }

        // Tente + masa + satıcı yer tutucusu + 4 ürün noktası; VendorStall stoğu kategoriye göre (hurdacı: hepsi, ucuz).
        private static void CreateStall(Transform parent, string name, Vector3 localPos, float yaw, Material table, Material awning,
            ProductCategory category, bool anyCategory, float markup)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            const float tableHeight = 0.8f;
            EnsureBox(root, "Masa", new Vector3(0f, tableHeight * 0.5f, 0f), new Vector3(0.8f, tableHeight, 2.2f), table);
            EnsureBox(root, "Tente", new Vector3(0.3f, 2.4f, 0f), new Vector3(1.8f, 0.08f, 2.6f), awning);
            EnsureBox(root, "Direk_1", new Vector3(1.1f, 1.2f, 1.2f), new Vector3(0.06f, 2.4f, 0.06f), table);
            EnsureBox(root, "Direk_2", new Vector3(1.1f, 1.2f, -1.2f), new Vector3(0.06f, 2.4f, 0.06f), table);
            EnsureBox(root, "Direk_3", new Vector3(-0.5f, 1.2f, 1.2f), new Vector3(0.06f, 2.4f, 0.06f), table);
            EnsureBox(root, "Direk_4", new Vector3(-0.5f, 1.2f, -1.2f), new Vector3(0.06f, 2.4f, 0.06f), table);

            GameObject seller = GameObject.CreatePrimitive(PrimitiveType.Capsule); // Satıcı yer tutucusu (karakter playtest'te).
            seller.name = "Satici_YerTutucu";
            seller.transform.SetParent(root, false);
            seller.transform.localPosition = new Vector3(0.9f, 1f, 0f);
            seller.GetComponent<MeshRenderer>().sharedMaterial = awning;

            var points = new Transform[4];
            for (int i = 0; i < points.Length; i++)
            {
                var point = new GameObject("UrunNoktasi_" + (i + 1)).transform;
                point.SetParent(root, false);
                point.localPosition = new Vector3(0f, tableHeight + 0.01f, -0.75f + i * 0.5f);
                point.localRotation = Quaternion.Euler(0f, -90f, 0f);
                points[i] = point;
            }

            var stall = root.gameObject.AddComponent<VendorStall>();
            var so = new SerializedObject(stall);
            SerializedProperty pointsProp = so.FindProperty("spawnPoints");
            pointsProp.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            var stock = new List<ProductData>();
            foreach (string guid in AssetDatabase.FindAssets("t:ProductData", new[] { Root + "/Data/Products" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ProductData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || !data.InPlaytest || data.Prefab == null) continue;
                if (anyCategory || data.Category == category) stock.Add(data);
            }
            SerializedProperty stockProp = so.FindProperty("stock");
            stockProp.arraySize = stock.Count;
            for (int i = 0; i < stock.Count; i++) stockProp.GetArrayElementAtIndex(i).objectReferenceValue = stock[i];
            so.FindProperty("markup").floatValue = markup;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Arayüze telefon ve öğretici görev zinciri ([T] telefon, sol üstte görev).
        private static void EnsurePhone()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Telefon") != null) return;
            var go = new GameObject("Telefon", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<PhoneQuests>();
            Report.AppendLine("+ Telefon ve öğretici görevler ([T])");
        }

        // Dükkân satışı: kapının yanında vitrin (müşteri buradakini alır) ve kasa ([E] fiyatlar). Yerlerini elle taşıyabilirsin.
        private static void EnsureShop(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            if (env.Find("Vitrin") == null)
            {
                Material glass = EnsureMaterial("MAT_Grey_Vitrin", new Color(0.85f, 0.75f, 0.45f));
                var vitrin = new GameObject("Vitrin");
                vitrin.transform.SetParent(env, false);
                vitrin.transform.localPosition = new Vector3(RoomWidthM * 0.5f - 1.1f, 0f, -RoomDepthM * 0.5f + 2.5f);
                const float h = 0.85f;
                EnsureBox(vitrin.transform, "Masa", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.8f, h, 2.2f), m["Mobilya"]);
                EnsureBox(vitrin.transform, "Tabela", new Vector3(0.38f, 1.6f, 0f), new Vector3(0.04f, 0.35f, 1.2f), glass);
                var zoneGo = new GameObject("VitrinAlani");
                zoneGo.transform.SetParent(vitrin.transform, false);
                zoneGo.transform.localPosition = new Vector3(0f, h + 0.35f, 0f);
                var box = zoneGo.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(0.8f, 0.7f, 2.2f);
                zoneGo.AddComponent<ShopDisplayZone>();
                Report.AppendLine("+ Dükkân vitrini (kapının yanında; müşteri buradakini alır)");
            }
            if (env.Find("Kasa") == null)
            {
                var kasa = new GameObject("Kasa");
                kasa.transform.SetParent(env, false);
                kasa.transform.localPosition = new Vector3(2.6f, 0f, -RoomDepthM * 0.5f + 2f);
                EnsureBox(kasa.transform, "Tezgah", new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 0.6f), m["Mobilya"]);
                EnsureBox(kasa.transform, "Yazarkasa", new Vector3(0f, 1.1f, 0f), new Vector3(0.35f, 0.2f, 0.3f), EnsureMaterial("MAT_Grey_Ekran", new Color(0.12f, 0.13f, 0.15f)));
                kasa.AddComponent<ShopRegister>();
                Report.AppendLine("+ Kasa ([E] vitrin fiyatları)");
            }

            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Dukkan") != null) return;
            var go = new GameObject("Dukkan", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<ShopFront>();
            Report.AppendLine("+ Dükkân müşterileri (vitrinden alır)");
        }

        private static void EnsureMenu()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("Menu") != null) return;
            var go = new GameObject("Menu", typeof(RectTransform));
            go.transform.SetParent(ui.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<GameMenu>();
            Report.AppendLine("+ Ana menü, duraklatma ([Esc]) ve ayarlar");
        }

        // ---------------- Para ve satıcı ----------------

        private static void EnsureWallet()
        {
            GameObject player = GameObject.Find(PlayerName);
            if (player == null || player.GetComponent<Wallet>() != null) return;
            player.AddComponent<Wallet>();
            Report.AppendLine("+ Cüzdan (başlangıç 5.000 TL)");
        }

        private static void EnsureMoneyHud()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("ParaGostergesi") != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text label = CreateText(ui.transform, "ParaGostergesi", font, 40, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-520f, -90f), new Vector2(-30f, -25f));
            label.fontStyle = FontStyle.Bold;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
            var hud = ui.GetComponent<MoneyHUD>();
            if (hud == null) hud = ui.AddComponent<MoneyHUD>();
            SetRef(hud, "label", label);
            Report.AppendLine("+ Para göstergesi (sağ üst)");
        }

        // Doğu duvarı önünde bir satıcı masası; üstünde 4 ürün satışta. İleride bit pazarına taşınacak.
        private static void EnsureVendor(Dictionary<string, Material> m)
        {
            Transform env = EnsureGroup(EnvGroup);
            if (env.Find("Satici") != null) return;
            Transform outdoorArea = env.Find("Dis_Alan");
            if (outdoorArea != null && outdoorArea.Find("Bit_Pazari") != null) return; // Satıcılar bit pazarına taşındı.

            var vendor = new GameObject("Satici");
            vendor.transform.SetParent(env, false);
            vendor.transform.localPosition = new Vector3(RoomWidthM * 0.5f - 0.75f, 0f, 1f);

            const float tableHeight = 0.8f;
            EnsureBox(vendor.transform, "Masa", new Vector3(0f, tableHeight * 0.5f, 0f), new Vector3(0.7f, tableHeight, 1.9f), m["Mobilya"]);

            var points = new Transform[4];
            for (int i = 0; i < points.Length; i++)
            {
                var point = new GameObject("UrunNoktasi_" + (i + 1)).transform;
                point.SetParent(vendor.transform, false);
                point.localPosition = new Vector3(0f, tableHeight + 0.01f, -0.7f + i * 0.46f);
                point.localRotation = Quaternion.Euler(0f, -90f, 0f); // Ürünler oyuncuya dönük.
                points[i] = point;
            }

            var stall = vendor.AddComponent<VendorStall>();
            var so = new SerializedObject(stall);
            SerializedProperty pointsProp = so.FindProperty("spawnPoints");
            pointsProp.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];

            var stock = new List<ProductData>();
            foreach (string guid in AssetDatabase.FindAssets("t:ProductData", new[] { Root + "/Data/Products" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<ProductData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null && data.InPlaytest && data.Prefab != null) stock.Add(data);
            }
            SerializedProperty stockProp = so.FindProperty("stock");
            stockProp.arraySize = stock.Count;
            for (int i = 0; i < stock.Count; i++) stockProp.GetArrayElementAtIndex(i).objectReferenceValue = stock[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            if (stock.Count == 0)
                Debug.LogWarning("[SceneBuilder] Satıcının stoğu boş. Önce 'Almost Original > Ürünleri Oluştur'a bas, sonra Satici'yi silip tekrar kur.");
            Report.AppendLine($"+ Satıcı masası ({stock.Count} ürün çeşidi, 4 ürün satışta)");
        }

        // ---------------- Depo alanları ve envanter ----------------

        // Ortamdaki her rafın içine bir depo alanı koyar (rafa konan ürün "depoda" sayılır).
        private static void EnsureStorageZones()
        {
            GameObject env = GameObject.Find(EnvGroup);
            if (env == null) return;
            foreach (Transform child in env.transform)
            {
                if (!child.name.StartsWith("Raf_") || child.Find("DepoAlani") != null) continue;
                var zoneGo = new GameObject("DepoAlani");
                zoneGo.transform.SetParent(child, false);
                zoneGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                var box = zoneGo.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.36f, 2.0f, 0.5f);
                var zone = zoneGo.AddComponent<StorageZone>();
                var so = new SerializedObject(zone);
                so.FindProperty("zoneName").stringValue = child.name.Replace("_", " ");
                so.ApplyModifiedPropertiesWithoutUndo();
                Report.AppendLine("+ Depo alanı: " + child.name);
            }
        }

        private static void EnsureInventoryPanel()
        {
            GameObject ui = GameObject.Find(UiName);
            if (ui == null || ui.transform.Find("EnvanterPaneli") != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var panelGo = new GameObject("EnvanterPaneli", typeof(RectTransform));
            panelGo.transform.SetParent(ui.transform, false);
            var panelRt = (RectTransform)panelGo.transform;
            panelRt.sizeDelta = new Vector2(1000f, 640f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.07f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            Text title = CreateText(panelGo.transform, "Baslik", font, 34, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -70f), new Vector2(-30f, -20f));
            title.text = "ENVANTER";
            title.fontStyle = FontStyle.Bold;

            Text body = CreateText(panelGo.transform, "Liste", font, 24, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(30f, 70f), new Vector2(-30f, -85f));
            body.supportRichText = true;
            body.verticalOverflow = VerticalWrapMode.Truncate;

            Text summary = CreateText(panelGo.transform, "Ozet", font, 22, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 20f), new Vector2(-30f, 60f));
            summary.color = new Color(1f, 0.75f, 0.4f);

            var panel = ui.GetComponent<InventoryPanel>();
            if (panel == null) panel = ui.AddComponent<InventoryPanel>();
            SetRef(panel, "panelRoot", panelGo);
            SetRef(panel, "bodyText", body);
            SetRef(panel, "summaryText", summary);
            panelGo.SetActive(false);
            Report.AppendLine("+ Envanter paneli (Tab)");
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        // ---------------- Yeni modeller -> prefab ----------------

        private static void ImportModelsAsPrefabs(string modelDir, string prefabDir, bool isItem)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { modelDir }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(modelPath);
                string prefabPath = prefabDir + "/" + name + ".prefab";
                if (File.Exists(prefabPath)) continue; // Prefab var: senin ayarların korunur.

                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null) continue;

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = name;
                AddFittedBoxCollider(instance);
                if (isItem) MakePickup(instance, PrettyName(name));
                else GameObjectUtility.SetStaticEditorFlags(instance, StaticEditorFlags.BatchingStatic);

                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);
                Report.AppendLine("+ Yeni model prefab oldu: " + name + (isItem ? " (alınabilir)" : " (dekor)"));
            }
        }

        private static void AddFittedBoxCollider(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds world = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) world.Encapsulate(renderers[i].bounds);

            var box = go.AddComponent<BoxCollider>();
            Vector3 lossy = go.transform.lossyScale;
            box.center = go.transform.InverseTransformPoint(world.center);
            box.size = new Vector3(
                world.size.x / Mathf.Max(lossy.x, 0.0001f),
                world.size.y / Mathf.Max(lossy.y, 0.0001f),
                world.size.z / Mathf.Max(lossy.z, 0.0001f));
        }

        // Dosya adı Türkçe karakter taşımaz; oyunda görünen ad buradan gelir (yoksa dosya adı).
        private static readonly Dictionary<string, string> PrettyNames = new Dictionary<string, string>
        {
            { "KayisiCekirdek", "Kayısı Çekirdek" }, { "SoyoOyunDuragi5", "Soyo Oyun Durağı 5" },
            { "BoskoProMatkap", "Bosko Pro 18V Matkap" }, { "BoskoProMatkap_Kutu", "Bosko Pro 18V Matkap Seti" },
        };

        private static string PrettyName(string file) => PrettyNames.TryGetValue(file, out string n) ? n : file;

        private static void MakePickup(GameObject go, string displayName)
        {
            var body = go.GetComponent<Rigidbody>();
            if (body == null) body = go.AddComponent<Rigidbody>();
            body.mass = 1f;
            var pickup = go.GetComponent<Pickup>();
            if (pickup == null) pickup = go.AddComponent<Pickup>();
            var so = new SerializedObject(pickup);
            so.FindProperty("displayName").stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Gerçek ürünler (URN_*) oluşturulduysa geçici Test_ eşyalarını sahneden ve klasörden kaldırır.
        // Prefab'lar kalıcı silinmez, işletim sisteminin çöp kutusuna gider.
        private static void RemoveTestItemsIfProductsExist()
        {
            bool hasProducts = false;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ItemPrefabsDir }))
            {
                if (Path.GetFileName(AssetDatabase.GUIDToAssetPath(guid)).StartsWith("URN_")) { hasProducts = true; break; }
            }
            if (!hasProducts) return;

            GameObject group = GameObject.Find(ItemsGroup);
            if (group != null)
            {
                for (int i = group.transform.childCount - 1; i >= 0; i--)
                {
                    GameObject child = group.transform.GetChild(i).gameObject;
                    string childName = child.name;
                    if (!childName.StartsWith(TestPrefix)) continue;
                    Object.DestroyImmediate(child);
                    Report.AppendLine("- Sahneden kaldırıldı: " + childName);
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ItemPrefabsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith(TestPrefix)) continue;
                if (AssetDatabase.MoveAssetToTrash(path)) Report.AppendLine("- Test eşyası çöpe: " + Path.GetFileName(path));
                else Debug.LogWarning("[SceneBuilder] Silinemedi: " + path);
            }
        }

        private static void CreateTestItems(Dictionary<string, Material> m)
        {
            CreateTestItem("Test_Kutu", PrimitiveType.Cube, new Vector3(0.3f, 0.2f, 0.25f), m["Esya"]);
            CreateTestItem("Test_Telefon", PrimitiveType.Cube, new Vector3(0.09f, 0.03f, 0.17f), m["Esya"]);
            CreateTestItem("Test_Sise", PrimitiveType.Cylinder, new Vector3(0.1f, 0.13f, 0.1f), m["Esya"]);
        }

        private static void CreateTestItem(string name, PrimitiveType shape, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            MakePickup(go, name.Replace("Test_", "") + " (test)");
            PrefabUtility.SaveAsPrefabAsset(go, ItemPrefabsDir + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
            Report.AppendLine("+ Test eşyası: " + name);
        }

        // ---------------- Prefab'ları sahneye yerleştir ----------------

        private static void PlaceNewPrefabs(string prefabDir, string groupName, bool isItem)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { prefabDir });
            if (guids.Length == 0) return;

            Transform group = EnsureGroup(groupName);
            // Sahnenin herhangi bir yerinde (ör. ürün masasının içinde) zaten duran prefab tekrar eklenmez.
            var placedPaths = new HashSet<string>();
            foreach (GameObject root in group.gameObject.scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                        placedPaths.Add(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject));

            int slot = group.childCount;
            foreach (string guid in guids)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab == null || placedPaths.Contains(AssetDatabase.GetAssetPath(prefab))) continue;
                if (isItem && !IsDesigned(prefab)) continue; // Tasarımı (gerçek modeli) olmayan gri kutu ürün sahneye gelmez.

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                instance.transform.position = isItem ? ItemSlot(slot) : PropSlot(slot);
                slot++;
                Report.AppendLine("+ Sahneye eklendi: " + prefab.name);
            }
        }

        // Gri kutu ürünlerde "Gorsel (gecici)" parçası var; gerçek model gelince bu parça değişir ve ürün "tasarlanmış" sayılır.
        private const string TempVisualName = "Gorsel (gecici)";

        private static bool IsDesigned(GameObject go) => FindDeepChild(go.transform, TempVisualName) == null;

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                Transform f = FindDeepChild(c, name);
                if (f != null) return f;
            }
            return null;
        }

        // Sahnede zaten duran gri kutu ürünler gizlenir (silinmez); tasarımı gelen ürün kendiliğinden görünür kalır.
        private static void HideUndesignedItems()
        {
            GameObject group = GameObject.Find(ItemsGroup);
            if (group == null) return;
            int hidden = 0;
            foreach (Transform child in group.transform)
            {
                if (!child.gameObject.activeSelf || IsDesigned(child.gameObject)) continue;
                child.gameObject.SetActive(false);
                hidden++;
            }
            if (hidden > 0) Report.AppendLine("- Tasarımı olmayan " + hidden + " gri kutu ürün gizlendi (oyun testi için: Gri Kutu Eşyaları Gizle - Göster)");
        }

        // Eşyalar tezgâhın üstüne sıra sıra; dolunca bir sıra arkaya.
        private static Vector3 ItemSlot(int index)
        {
            const int perRow = 6;
            float spacing = (BenchSizeM.x - 0.3f) / (perRow - 1);
            int row = (index / perRow) % 2;
            int col = index % perRow;
            float x = BenchPosition.x - BenchSizeM.x * 0.5f + 0.15f + col * spacing;
            float z = BenchPosition.z - 0.2f + row * 0.35f;
            float y = BenchHeightM + 0.15f + (index / (perRow * 2)) * 0.3f; // Taşarsa üst üste düşer.
            return new Vector3(x, y, z);
        }

        // Dekorlar doğu duvarı önünde bekleme sırası; yerini sen ayarlarsın.
        private static Vector3 PropSlot(int index)
        {
            return new Vector3(RoomWidthM * 0.5f - 1.2f, 0f, -RoomDepthM * 0.5f + 1f + index * 1.5f);
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[SceneBuilder] {target.GetType().Name}.{field} bulunamadı.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
