// ============================================================================
// Almost Original: Fake & Flip Simulator · IInspectAction.cs
// Mekanik: Arayüz: inceleme ekranında [F] ile eşyaya özel eylem (ör. dizüstünün ekranını açmak).
// Neden:   İnceleme ekranına eşya başına özel davranış eklemek için.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// İnceleme ekranında (Q) [F] ile yapılan eşyaya özel eylem (ör. dizüstünün ekranını açıp kapatmak).
    /// </summary>
    public interface IInspectAction
    {
        string InspectPrompt { get; }
        void InspectAction();
    }
}
