// ============================================================================
// Almost Original: Fake & Flip Simulator · DayStats.cs
// Mekanik: Günün sayaçları: yapılan işler ve para girişi/çıkışı; gün geçince sıfırlanır.
// Neden:   Gün sonu özetini sistemleri birbirine bağlamadan toplamak için (her sistem sadece Record
//          çağırır).
// ============================================================================

using UnityEngine;

namespace AlmostOriginal.Day
{
    /// <summary>
    /// Günün sayaçları (gün sonu özeti için). Sistemler olay olunca Record çağırır; para girişi/çıkışı cüzdandan izlenir.
    /// Statik ve basit: prototip, kayıt yok. Gün geçince Reset.
    /// </summary>
    public static class DayStats
    {
        public enum Kind { Satildi, TamirEdildi, CakmaUretildi, Sokuldu, Yoklandi, SatinAlindi, SahteAlindi, DukkandaSatildi }

        private const int KindCount = 8;
        private static readonly int[] Counts = new int[KindCount];
        private static readonly int[] Totals = new int[KindCount]; // Oyun boyunca (görevler için; gün geçince sıfırlanmaz).

        public static int Income { get; private set; }
        public static int Spending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reset();
            for (int i = 0; i < Totals.Length; i++) Totals[i] = 0;
        }

        /// <summary>Ana menüden yeni oyun: oyun boyu toplamlar da sıfırlanır.</summary>
        public static void ResetForNewGame() => ResetStatics();

        public static void Record(Kind kind)
        {
            Counts[(int)kind]++;
            Totals[(int)kind]++;
        }

        public static int Count(Kind kind) => Counts[(int)kind];

        /// <summary>Oyunun başından beri toplam (görevler bunu kullanır).</summary>
        public static int Total(Kind kind) => Totals[(int)kind];

        public static void AddMoneyDelta(int delta)
        {
            if (delta > 0) Income += delta;
            else Spending -= delta;
        }

        public static void Reset()
        {
            for (int i = 0; i < Counts.Length; i++) Counts[i] = 0;
            Income = 0;
            Spending = 0;
        }
    }
}
