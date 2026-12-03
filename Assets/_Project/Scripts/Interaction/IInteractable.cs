// ============================================================================
// Almost Original: Fake & Flip Simulator · IInteractable.cs
// Mekanik: Arayüz: oyuncunun bakıp [E] ile etkileşebileceği her şey (eşya, kapı, tezgâh, müşteri).
// Neden:   Sistemleri birbirine bağlamadan ortak bir etkileşim dili kurmak için.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Oyuncunun bakıp E ile etkileşebileceği her şey (eşya, kapı, tezgâh, müşteri...).
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Ekranda gösterilecek yazı. Her karede çağrılmaz; sadece hedef değişince.</summary>
        string Prompt { get; }

        /// <summary>Şu an etkileşime açık mı (ör. elde eşya varken başka eşya alınamaz).</summary>
        bool CanInteract(Interactor interactor);

        void Interact(Interactor interactor);
    }
}
