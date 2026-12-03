// ============================================================================
// Almost Original: Fake & Flip Simulator · IHeldUse.cs
// Mekanik: Arayüz: elde eşya varken bakılan nesneye [F] ile yapılan iş (ör. ürünü kutusuna koymak).
// Neden:   Normal F eylemleri el boşken çalışır; el doluyken çalışanları ayırmak için.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Elde bir eşya varken bakılan nesneye [F] ile yapılan iş (ör. ürünü kutusuna geri koymak).
    /// Normal F eylemleri (ISecondaryInteractable) sadece el boşken çalışır; bu, el doluyken çalışanlar için.
    /// </summary>
    public interface IHeldUse
    {
        /// <summary>Yazı her karede sorulur: sabit bir string döndür (tahsis olmasın).</summary>
        string HeldPrompt { get; }
        bool CanUseWithHeld(Interactor interactor);
        void UseWithHeld(Interactor interactor);
        /// <summary>Yapılamıyorsa oyuncuya gösterilecek kısa sebep (ör. "Bu kutuya ait değil"); ilgisizse null. Sabit string döndür.</summary>
        string HeldBlockedReason(Interactor interactor);
    }
}
