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

        private ProductInstance _product;
        private RepairMinigame _minigame;

        public string SecondaryPrompt => Prompt;

        internal void Init(RepairMinigame minigame)
        {
            _minigame = minigame;
            _product = GetComponent<ProductInstance>();
        }

        public bool CanSecondary(Interactor interactor)
        {
            if (_minigame == null || _product == null || _minigame.IsOpen) return false;
            if (_product.Condition != ProductCondition.Bozuk || _product.IsHeld) return false;
            if (TryGetComponent(out ForSaleTag sale) && sale.Active) return false; // Satıcının malı.
            return RepairBenchZone.IsOnBench(transform.position);
        }

        public void Secondary(Interactor interactor) => _minigame.Begin(_product);
    }
}
