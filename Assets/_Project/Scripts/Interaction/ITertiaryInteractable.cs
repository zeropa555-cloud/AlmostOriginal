// ============================================================================
// Almost Original: Fake & Flip Simulator · ITertiaryInteractable.cs
// Mekanik: Arayüz: [G] ile yapılan üçüncü eylem (ör. 'Sök').
// Neden:   Bozuk üründe hem tamir hem söküm seçeneği sunabilmek için.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// G tuşuyla yapılan üçüncü eylem (ör. tezgâhtaki ürünü "Sök"). E ve F eylemleriyle aynı nesnede durabilir;
    /// yazıları yan yana gösterilir, böylece bozuk üründe hem "[F] Tamir et" hem "[G] Sök" seçilebilir.
    /// </summary>
    public interface ITertiaryInteractable
    {
        string TertiaryPrompt { get; }
        bool CanTertiary(Interactor interactor);
        void Tertiary(Interactor interactor);
    }
}
