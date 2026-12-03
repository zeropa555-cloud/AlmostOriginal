// ============================================================================
// Almost Original: Fake & Flip Simulator · ISecondaryInteractable.cs
// Mekanik: Arayüz: [F] ile yapılan ikinci eylem (ör. 'Tamir et').
// Neden:   Aynı nesnede birden fazla eylem olabilsin ve yazıları yan yana görünsün diye.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// F tuşuyla yapılan ikinci eylem (ör. tezgâhtaki bozuk ürünü "Tamir et").
    /// E ile alma (IInteractable) ile aynı nesnede birlikte durabilir; yazıları yan yana gösterilir.
    /// </summary>
    public interface ISecondaryInteractable
    {
        string SecondaryPrompt { get; }
        bool CanSecondary(Interactor interactor);
        void Secondary(Interactor interactor);
    }
}
