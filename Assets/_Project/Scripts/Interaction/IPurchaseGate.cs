// ============================================================================
// Almost Original: Fake & Flip Simulator · IPurchaseGate.cs
// Mekanik: Arayüz: bir eşyayı almadan önce geçilmesi gereken kapı (ör. önce para öde).
// Neden:   Pickup ekonomiyi bilmesin, bağımlılık tek yönlü kalsın diye.
// ============================================================================

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Bir eşyayı almadan önce geçilmesi gereken kapı (ör. satıcının ürünü: önce para öde).
    /// Pickup bunu bilir ama ekonomi sistemini bilmez; bağımlılık tek yönlü kalır.
    /// </summary>
    public interface IPurchaseGate
    {
        /// <summary>Kapı hâlâ geçerli mi (satın alınınca false olur).</summary>
        bool Active { get; }

        /// <summary>Kapı geçerliyken gösterilecek yazı (fiyat, "paran yetmiyor" vb.).</summary>
        string Prompt { get; }

        /// <summary>Ödemeyi dener; başarılıysa true ve eşya alınır.</summary>
        bool TryPurchase(Interactor buyer);
    }
}
