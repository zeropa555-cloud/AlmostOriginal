// ============================================================================
// Almost Original: Fake & Flip Simulator · MoneyFormat.cs
// Mekanik: Para miktarını ekranda tek biçimde yazar.
// Neden:   Tüm arayüzde aynı para gösterimi için.
// ============================================================================

using System.Globalization;

namespace AlmostOriginal.Economy
{
    /// <summary>Para yazısı tek yerde: "12.500 TL". (₺ işareti varsayılan yazı tipinde olmayabilir.)</summary>
    public static class MoneyFormat
    {
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        public static string Format(int amount) => amount.ToString("N0", Turkish) + " TL";
    }
}
