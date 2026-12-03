// ============================================================================
// Almost Original: Fake & Flip Simulator · DismantleAction.cs
// Mekanik: Ürüne '[G] Sök' eylemini ekler (tezgâhtaysa ve senin malınsa).
// Neden:   Söküm seçeneğini tamirle yan yana sunmak için.
// ============================================================================

using AlmostOriginal.Economy;
using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Ürüne "[G] Sök (parçalarına ayır)" eylemini ekler: her ürün (orijinal, bozuk, hurda, sahte) tamir tezgâhındaysa ve senin malınsa.
    /// DismantleMinigame bunu her ürüne kendisi ekler; prefab'lara elle eklemek gerekmez.
    /// </summary>
    [RequireComponent(typeof(ProductInstance))]
    public sealed class DismantleAction : MonoBehaviour, ITertiaryInteractable
    {
        private const string Prompt = "[G]  Sök (parçalarına ayır)";

        private ProductInstance _product;
        private DismantleMinigame _minigame;

        public string TertiaryPrompt => Prompt;

        internal void Init(DismantleMinigame minigame)
        {
            _minigame = minigame;
            _product = GetComponent<ProductInstance>();
        }

        public bool CanTertiary(Interactor interactor)
        {
            if (_minigame == null || _product == null || _minigame.IsOpen || _product.IsHeld) return false;
            if (_product.Data == null || _product.Data.Parts.Length == 0) return false;
            if (TryGetComponent(out ForSaleTag sale) && sale.Active) return false; // Satıcının malı.
            return RepairBenchZone.IsOnBench(transform.position);
        }

        public void Tertiary(Interactor interactor) => _minigame.Begin(_product);
    }
}
