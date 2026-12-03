// ============================================================================
// Almost Original: Fake & Flip Simulator · InspectAction.cs
// Mekanik: Ürüne '[F] Yokla' eylemini ekler: satıcıda bir kez, kendi malında kesin sonuç alınana
//          kadar.
// Neden:   Satın almadan önce sınırlı bilgiyle karar verme gerilimi için.
// ============================================================================

using AlmostOriginal.Interaction;
using AlmostOriginal.Products;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Ürüne "[F] Yokla" eylemini ekler: orijinal mi sahte mi bilinmeyen ürünlerde (satıcı masasında da, senin malında da).
    /// InspectMinigame bunu her ürüne kendisi ekler; prefab'lara elle eklemek gerekmez.
    /// </summary>
    [RequireComponent(typeof(ProductInstance))]
    public sealed class InspectAction : MonoBehaviour, ISecondaryInteractable
    {
        private const string Prompt = "[F]  Yokla";

        private ProductInstance _product;
        private InspectMinigame _minigame;

        public string SecondaryPrompt => Prompt;

        internal void Init(InspectMinigame minigame)
        {
            _minigame = minigame;
            _product = GetComponent<ProductInstance>();
        }

        // Satıcıda: bir kez, belirsiz olabilir. Kendi malımızda: kesin sonuç alınana kadar yoklanabilir.
        public bool CanSecondary(Interactor interactor)
        {
            if (_minigame == null || _product == null || _minigame.IsOpen || _product.IsHeld) return false;
            bool onSale = TryGetComponent(out AlmostOriginal.Economy.ForSaleTag sale) && sale.Active;
            return onSale ? _product.NeedsInspection : _product.CanInspectAtHome;
        }

        public void Secondary(Interactor interactor) => _minigame.Begin(_product);
    }
}
