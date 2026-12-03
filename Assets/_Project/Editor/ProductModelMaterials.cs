// ============================================================================
// Almost Original: Fake & Flip Simulator · ProductModelMaterials.cs
// Mekanik: İçe aktarma kuralı: Models/Items'taki modelin malzemesine aynı adlı dokuyu otomatik
//          bağlar (URP Lit).
// Neden:   Model ve dokuyu her seferinde elle eşleştirmemek için.
// ============================================================================

using System.IO;
using UnityEditor;
using UnityEngine;

namespace AlmostOriginal.EditorTools
{
    /// <summary>
    /// Models/Items içindeki bir model (FBX) içe aktarılırken malzemesine dokusunu bağlar.
    /// Kural: "KayisiFon18Pro_Kutu.fbx" için "Textures/Products/T_KayisiFon18Pro_Kutu.png" varsa
    /// malzeme URP Lit olur ve Base Map bu doku olur (karton gibi mat). Doku yoksa dokunmaz.
    /// FBX'e gömülü doku gerekmez; doku değişince model kendiliğinden yeniden içe aktarılır.
    /// </summary>
    public sealed class ProductModelMaterials : AssetPostprocessor
    {
        private const string ModelsDir = "Assets/_Project/Models/Items/";
        private const string TexturesDir = "Assets/_Project/Textures/Products/";

        private void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith(ModelsDir)) return;
            string texPath = TexturesDir + "T_" + Path.GetFileNameWithoutExtension(assetPath) + ".png";
            context.DependsOnArtifact(texPath); // Doku önce içe aktarılsın; değişince model yeniden işlensin.
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null) material.shader = lit;
            material.SetTexture("_BaseMap", tex);
            material.SetTexture("_MainTex", tex);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.15f);
        }
    }
}
