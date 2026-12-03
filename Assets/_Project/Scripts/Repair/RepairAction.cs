// ============================================================================
// Almost Original: Fake & Flip Simulator · RepairAction.cs
// Mekanik: Ürüne '[F] Tamir et' eylemini ekler: ürün bozuksa, tezgâhtaysa ve senin malınsa.
// Neden:   Tamiri doğru yerde ve doğru üründe açmak; olmuyorsa nedenini söylemek için.
// ============================================================================

using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Ürüne "[F] Tamir et" eylemini ekler: ürün bozuksa, tamir tezgâhının üstündeyse ve senin malınsa.
    /// RepairMinigame bunu her ürüne kendisi ekler; prefab'lara elle eklemek gerekmez.
    /// </summary>
    [RequireComponent(typeof(ProductInstance))]
    public sealed class RepairAction : MonoBehaviour, ISecondaryInteractable
    {
        private const string Prompt = "[F]  Tamir et";
        // Bozuk olmayan ürün tezgâhtayken neden tamir edilemediğini söyler (oyuncu şaşırmasın).
        private const string WorkingPrompt = "Sağlam: tamire gerek yok";
        private const string RepairedPrompt = "Zaten tamirli";
        private const string JunkPrompt = "Hurda: tamir edilemez, [G] ile sök";
        private const string FakePrompt = "Sahte: tamire değmez, [G] ile sök";

        private ProductInstance _product;
        private RepairMinigame _minigame;

        public string SecondaryPrompt
        {
            get
            {
                if (_product == null) return Prompt;
                switch (_product.ShownCondition) // Gerçeği değil oyuncunun gördüğünü kullan (yoklanmamış sahte sağlam görünür).
                {
                    case ProductCondition.Bozuk: return Prompt;
                    case ProductCondition.Tamirli: return RepairedPrompt;
                    case ProductCondition.Hurda: return JunkPrompt;
                    case ProductCondition.Sahte: return FakePrompt;
                    default: return WorkingPrompt;
                }
            }
        }

        internal void Init(RepairMinigame minigame)
        {
            _minigame = minigame;
            _product = GetComponent<ProductInstance>();
        }

        public bool CanSecondary(Interactor interactor)
        {
            if (_minigame == null || _product == null || _minigame.IsOpen) return false;
            if (_product.IsHeld) return false;
            // Bozuk değilse sadece bilgi yazısı; yoklanabiliyorsa yoklamanın önüne geçmesin.
            if (_product.Condition != ProductCondition.Bozuk && _product.CanInspectAtHome) return false;
            if (TryGetComponent(out ForSaleTag sale) && sale.Active) return false; // Satıcının malı.
            return RepairBenchZone.IsOnBench(transform.position);
        }

        public void Secondary(Interactor interactor)
        {
            if (_product.Condition == ProductCondition.Bozuk) _minigame.Begin(_product); // Diğerlerinde sadece bilgi yazısı.
        }
    }
}
