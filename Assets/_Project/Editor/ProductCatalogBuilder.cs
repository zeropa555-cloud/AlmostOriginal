// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductCatalogBuilder.cs
// Mekanik: Editör aracı: Ürünler tablosundaki 18 ürünü ProductData dosyası ve geçici gri kutu
//          prefabı olarak Unity'ye aktarır.
// Neden:   Ürün listesi tasarım tablosunda kalsın, oyuna tek tıkla gelsin diye.
// ============================================================================

using System.IO;
using System.Text;
using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using UnityEditor;
using UnityEngine;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Ürünler sekmesindeki 18 ürünü Unity'ye aktarır.
    /// Menü: Almost Original > Ürünleri Oluştur
    ///
    /// - Data/Products içine her ürün için bir ProductData dosyası (URN_*.asset) oluşturur.
    /// - Her ürün için geçici gri kutu prefab'ı yapar (gerçek model gelince prefab'ın içine koyarsın).
    /// - Playtest ürünleri Prefabs/Items'a gider: "Sahneyi Kur - Güncelle" onları tezgâha koyar.
    ///   Prolog ürünleri Prefabs/ItemsProlog'a gider: sahneye otomatik konmaz.
    /// - Var olan dosyalara dokunmaz: Inspector'da değiştirdiğin fiyatlar ve prefab ayarların korunur.
    /// Soğuk yol (sadece editörde, butona basınca).
    /// </summary>
    public static class ProductCatalogBuilder
    {
        private const string DataDir = "Assets/_Project/Data/Products";
        private const string PlaytestPrefabDir = "Assets/_Project/Prefabs/Items";
        private const string PrologPrefabDir = "Assets/_Project/Prefabs/ItemsProlog";
        private const string MaterialsDir = "Assets/_Project/Materials/Greybox";

        private const ProductMinigames TSS = ProductMinigames.Tamir | ProductMinigames.Sahte | ProductMinigames.Sokum;
        private const ProductMinigames TS = ProductMinigames.Tamir | ProductMinigames.Sahte;
        private const ProductMinigames TK = ProductMinigames.Tamir | ProductMinigames.Sokum;

        private struct Seed
        {
            public string Id, Name, Type, Broken;
            public ProductCategory Category;
            public string[] Parts;
            public PriceRange Buy, Sell, FakeSell;
            public bool Fakeable;
            public int FakeCost;
            public string[] Tells;
            public ProductMinigames Games;
            public bool Playtest;
            public Vector3 SizeM;
            public PrimitiveType Shape;
        }

        private static PriceRange P(int a, int b) => new PriceRange(a, b);

        // Kaynak: Yol Haritası > Ürünler sekmesi (14 Kasım 2026). Fiyatlar başlangıç tahmini.
        // Parça sırası dıştan içe: tamir mini oyununda söküm bu sırayla yapılır.
        private static readonly Seed[] Seeds =
        {
            S("telefon", "Kayısı Fon 18 Pro", "Akıllı telefon", ProductCategory.Elektronik, "Kırık ekran / şişmiş pil",
                new[] { "Kasa", "Ekran", "Batarya", "Kamera", "Anakart" }, P(1500, 3000), P(9000, 12000), true, 2500, P(6000, 8000),
                new[] { "Logo yazı tipi", "Seri no etiketi", "Kutu baskı kalitesi" }, TSS, true, new Vector3(0.08f, 0.012f, 0.16f)),
            S("kulaklik", "Kayısı Çekirdek", "Kablosuz kulaklık", ProductCategory.Elektronik, "Bir taraf ses vermiyor",
                new[] { "Kutu", "Şarj kutusu", "Pil", "Sol kulaklık", "Sağ kulaklık" }, P(300, 600), P(2500, 3500), true, 400, P(1500, 2200),
                new[] { "Eşleşme adı", "Kutudaki hologram", "Şarj kutusu menteşesi" }, TSS, true, new Vector3(0.07f, 0.035f, 0.055f)),
            S("tablet", "Kayısı Tabla Air", "Tablet", ProductCategory.Elektronik, "Ekran çatlak / şarj almıyor",
                new[] { "Kalem", "Kasa", "Ekran", "Batarya", "Anakart" }, P(1200, 2500), P(8000, 11000), true, 2000, P(5000, 7000),
                new[] { "Kalem uyumu", "Menü yazı tipi", "Kasa ağırlığı" }, TSS, true, new Vector3(0.18f, 0.01f, 0.25f)),
            S("laptop", "Kayısı Defter Air", "Dizüstü bilgisayar", ProductCategory.Elektronik, "Klavyeye çay dökülmüş",
                new[] { "Şarj aleti", "Kasa", "Klavye", "Batarya", "Ekran", "Anakart" }, P(3000, 6000), P(20000, 28000), false, 0, P(0, 0),
                new string[0], TK, false, new Vector3(0.30f, 0.02f, 0.21f)),
            S("akilli_saat", "Samsara Nebula Saat", "Akıllı saat", ProductCategory.Elektronik, "Açılmıyor / kayış kopuk",
                new[] { "Kayış", "Kasa", "Ekran", "Pil" }, P(500, 1200), P(4000, 5500), true, 700, P(2500, 3500),
                new[] { "Kayış tokası", "Açılış logosu", "Arka kapak gravürü" }, TSS, true, new Vector3(0.05f, 0.015f, 0.05f)),
            S("konsol", "Soyo Oyun Durağı 5", "Oyun konsolu", ProductCategory.Elektronik, "Aşırı ısınıp kapanıyor",
                new[] { "Kol", "Kol", "Kasa", "Disk okuyucu", "Fan", "Güç kartı" }, P(2000, 4000), P(12000, 15000), false, 0, P(0, 0),
                new string[0], TK, false, new Vector3(0.40f, 0.10f, 0.26f)),

            S("ayakkabi", "Zafer Rüzgâr Maks", "Spor ayakkabı", ProductCategory.Giyim, "Taban açılmış / kirli",
                new[] { "Kutu", "Bağcık", "İç etiket", "Saya", "Taban" }, P(200, 500), P(3000, 4500), true, 350, P(1800, 2500),
                new[] { "Dikiş aralığı", "İç etiket kodu", "Taban logosu" }, TS, true, new Vector3(0.30f, 0.12f, 0.11f)),
            S("canta", "Lucien Voltan", "Deri çanta", ProductCategory.Giyim, "Fermuar bozuk / yıpranmış",
                new[] { "Toz torbası", "Metal logo", "Fermuar", "Astar", "Gövde" }, P(400, 900), P(15000, 20000), true, 900, P(6000, 9000),
                new[] { "Fermuar markası", "Dikiş sayısı", "Metal logo ağırlığı" }, TS, true, new Vector3(0.35f, 0.25f, 0.15f)),
            S("forma", "Üç Şerit", "Futbol forması", ProductCategory.Giyim, "Baskı soyulmuş",
                new[] { "Numara", "Sponsor baskısı", "Arma", "Kumaş" }, P(100, 250), P(1800, 2500), true, 150, P(900, 1300),
                new[] { "Arma işleme mi baskı mı", "Yaka etiketi", "Kumaş dokusu" }, TS, true, new Vector3(0.30f, 0.04f, 0.25f)),
            S("kot_ceket", "Levent Denim 510", "Kot ceket", ProductCategory.Giyim, "Düğmesi eksik / yırtık",
                new[] { "Düğmeler", "Deri etiket", "İç etiket", "Kumaş" }, P(150, 400), P(2000, 3000), true, 250, P(1200, 1700),
                new[] { "Düğme gravürü", "Deri etiket", "Dikiş rengi" }, TS, true, new Vector3(0.35f, 0.08f, 0.30f)),
            S("mont", "The South Slope", "Mont", ProductCategory.Giyim, "Fermuar bozuk / lekeli",
                new[] { "Logo nakışı", "Fermuar", "Kumaş", "Dolgu" }, P(300, 700), P(5000, 7000), true, 600, P(2500, 3500),
                new[] { "Logo nakışı", "İç dolgu", "Fermuar çekeceği" }, TS, false, new Vector3(0.40f, 0.12f, 0.35f)),
            S("kol_saati", "Rovaltex Dalgıç", "Kol saati (lüks)", ProductCategory.Giyim, "Durmuş / camı çizik",
                new[] { "Kordon", "Kasa", "Kadran", "Mekanizma" }, P(800, 2000), P(40000, 60000), true, 1500, P(10000, 18000),
                new[] { "Saniye ibresi akışı", "Arka kapak seri no", "Ağırlık" }, TS, false, new Vector3(0.045f, 0.014f, 0.045f)),

            S("kahve_makinesi", "Nostresso", "Kahve makinesi", ProductCategory.EvEsyasi, "Isıtmıyor / sızdırıyor",
                new[] { "Filtre kolu", "Hazne", "Kasa", "Pompa", "Rezistans" }, P(500, 1200), P(6000, 8000), true, 1500, P(3500, 4500),
                new[] { "Pompa basıncı", "Plastik kalitesi", "Güvenlik etiketi" }, TSS, true, new Vector3(0.25f, 0.30f, 0.35f)),
            S("sac_kurutma", "Dryzon", "Saç kurutma makinesi", ProductCategory.EvEsyasi, "Sıcak üflemiyor",
                new[] { "Başlık", "Kablo", "Kasa", "Motor", "Rezistans" }, P(100, 300), P(1500, 2200), true, 250, P(900, 1200),
                new[] { "Kablo kalınlığı", "Isı ayarı", "Etiket" }, TSS, true, new Vector3(0.25f, 0.10f, 0.10f)),
            S("blender", "Felix Mutfak", "Blender", ProductCategory.EvEsyasi, "Bıçak dönmüyor",
                new[] { "Hazne", "Bıçak", "Kasa", "Motor" }, P(150, 400), P(1800, 2500), true, 300, P(1000, 1400),
                new[] { "Bıçak çeliği", "Hazne cam mı plastik mi", "Motor sesi" }, TSS, true, new Vector3(0.15f, 0.40f, 0.15f)),
            S("robot_supurge", "iSüpür Tango", "Robot süpürge", ProductCategory.EvEsyasi, "Duvara çarpıp duruyor",
                new[] { "Fırça", "Kasa", "Sensör", "Batarya", "Motor" }, P(800, 1800), P(8000, 10000), false, 0, P(0, 0),
                new string[0], TK, false, new Vector3(0.33f, 0.09f, 0.33f), PrimitiveType.Cylinder),
            S("tencere", "Tavalé", "Tencere seti", ProductCategory.EvEsyasi, "Dibi yanık / sapı kırık",
                new[] { "Kapaklar", "Saplar", "Tencere", "Tencere", "Tencere" }, P(200, 500), P(3000, 4000), true, 400, P(1500, 2200),
                new[] { "Taban kalınlığı", "Yapışmaz kaplama", "Sap vidası" }, TS, false, new Vector3(0.30f, 0.20f, 0.30f), PrimitiveType.Cylinder),
            S("matkap", "Bosko Pro", "Şarjlı matkap", ProductCategory.EvEsyasi, "Batarya şişmiş / mandren sıkışık",
                new[] { "Mandren", "Batarya", "Kasa", "Motor" }, P(300, 800), P(4000, 5500), true, 800, P(2000, 3000),
                new[] { "Motor gücü", "Batarya etiketi", "Kasa rengi tonu" }, TSS, false, new Vector3(0.20f, 0.22f, 0.08f)),
        };

        private static Seed S(string id, string name, string type, ProductCategory category, string broken, string[] parts,
            PriceRange buy, PriceRange sell, bool fakeable, int fakeCost, PriceRange fakeSell, string[] tells,
            ProductMinigames games, bool playtest, Vector3 sizeM, PrimitiveType shape = PrimitiveType.Cube)
        {
            return new Seed
            {
                Id = id, Name = name, Type = type, Category = category, Broken = broken, Parts = parts,
                Buy = buy, Sell = sell, Fakeable = fakeable, FakeCost = fakeCost, FakeSell = fakeSell,
                Tells = tells, Games = games, Playtest = playtest, SizeM = sizeM, Shape = shape,
            };
        }

        [MenuItem("Almost Original/Ürünleri Oluştur", priority = 10)]
        public static void BuildCatalog()
        {
            var report = new StringBuilder();
            EnsureFolder(DataDir);
            EnsureFolder(PlaytestPrefabDir);
            EnsureFolder(PrologPrefabDir);

            foreach (Seed seed in Seeds)
            {
                ProductData data = EnsureData(seed, report);
                if (data.Prefab == null)
                {
                    GameObject prefab = CreatePlaceholderPrefab(seed, data, report);
                    data.EditorSetPrefab(prefab);
                    EditorUtility.SetDirty(data);
                }
            }

            AssetDatabase.SaveAssets();
            string summary = report.Length == 0 ? "Bütün ürünler zaten var, yeni bir şey eklenmedi." : report.ToString();
            summary += "\nTezgâha koymak için: Almost Original > Sahneyi Kur - Güncelle";
            Debug.Log("[ProductCatalogBuilder] Bitti.\n" + summary);
            EditorUtility.DisplayDialog("Almost Original - Ürünler", summary, "Tamam");
        }

        private static ProductData EnsureData(Seed seed, StringBuilder report)
        {
            string path = DataDir + "/URN_" + seed.Id + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<ProductData>(path);
            if (existing != null) return existing; // Senin değişikliklerin korunur.

            var data = ScriptableObject.CreateInstance<ProductData>();
            var parts = new ProductPart[seed.Parts.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = new ProductPart { name = seed.Parts[i] };
            data.EditorInitialize(seed.Id, seed.Name, seed.Type, seed.Category, seed.Broken, parts, seed.Buy, seed.Sell,
                seed.Fakeable, seed.FakeCost, seed.FakeSell, seed.Tells, seed.Games, seed.Playtest);
            AssetDatabase.CreateAsset(data, path);
            report.AppendLine("+ Ürün verisi: " + seed.Name);
            return data;
        }

        private static GameObject CreatePlaceholderPrefab(Seed seed, ProductData data, StringBuilder report)
        {
            string dir = seed.Playtest ? PlaytestPrefabDir : PrologPrefabDir;
            string path = dir + "/URN_" + seed.Id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            // Kök boş nesne, görsel alt nesnede: gerçek model gelince sadece "Gorsel"i değiştirirsin.
            var root = new GameObject("URN_" + seed.Id);
            GameObject visual = GameObject.CreatePrimitive(seed.Shape);
            visual.name = "Gorsel (gecici)";
            visual.transform.SetParent(root.transform, false);
            Vector3 scale = seed.SizeM;
            if (seed.Shape == PrimitiveType.Cylinder) scale.y *= 0.5f; // Unity silindiri 2 birim boyunda.
            visual.transform.localScale = scale;
            visual.transform.localPosition = new Vector3(0f, seed.SizeM.y * 0.5f, 0f); // Pivot tabanda.
            visual.GetComponent<Renderer>().sharedMaterial = CategoryMaterial(seed.Category);
            if (seed.Shape == PrimitiveType.Cylinder)
            {
                // Basık silindirde kapsül collider top gibi davranır; kutu collider ile düz durur.
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.AddComponent<BoxCollider>();
            }

            var body = root.AddComponent<Rigidbody>();
            body.mass = Mathf.Clamp(seed.SizeM.x * seed.SizeM.y * seed.SizeM.z * 400f, 0.1f, 8f);
            root.AddComponent<Pickup>();
            var instance = root.AddComponent<ProductInstance>();
            var so = new SerializedObject(instance);
            so.FindProperty("data").objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            report.AppendLine("+ Geçici prefab: " + seed.Name + (seed.Playtest ? " (playtest, tezgâha konacak)" : " (prolog)"));
            return prefab;
        }

        private static Material CategoryMaterial(ProductCategory category)
        {
            switch (category)
            {
                case ProductCategory.Elektronik: return EnsureMaterial("MAT_Grey_Elektronik", new Color(0.25f, 0.45f, 0.85f));
                case ProductCategory.Giyim: return EnsureMaterial("MAT_Grey_Giyim", new Color(0.65f, 0.35f, 0.75f));
                default: return EnsureMaterial("MAT_Grey_EvEsyasi", new Color(0.95f, 0.55f, 0.18f));
            }
        }

        private static Material EnsureMaterial(string name, Color color)
        {
            EnsureFolder(MaterialsDir);
            string path = MaterialsDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[ProductCatalogBuilder] URP Lit shader bulunamadı.");
                shader = Shader.Find("Standard");
            }
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        }
    }
}
