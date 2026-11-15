using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Shop
{
    /// <summary>Dükkân kasası: [E] ile vitrin fiyat ekranını açar (ShopFront).</summary>
    public sealed class ShopRegister : MonoBehaviour, IInteractable
    {
        private const string PromptText = "[E]  Kasa: vitrin fiyatları";
        private ShopFront _front;

        public string Prompt => PromptText;

        private void Start() => _front = FindAnyObjectByType<ShopFront>();

        public bool CanInteract(Interactor interactor) => _front != null && !_front.IsOpen && interactor.Held == null;

        public void Interact(Interactor interactor) => _front.Open();
    }
}
