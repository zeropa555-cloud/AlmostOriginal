using UnityEngine;

namespace AlmostOriginal.Day
{
    /// <summary>
    /// Günün sayaçları (gün sonu özeti için). Sistemler olay olunca Record çağırır; para girişi/çıkışı cüzdandan izlenir.
    /// Statik ve basit: prototip, kayıt yok. Gün geçince Reset.
    /// </summary>
    public static class DayStats
    {
        public enum Kind { Satildi, TamirEdildi, CakmaUretildi, Sokuldu, Yoklandi }

        private static readonly int[] Counts = new int[5];

        public static int Income { get; private set; }
        public static int Spending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();

        public static void Record(Kind kind) => Counts[(int)kind]++;

        public static int Count(Kind kind) => Counts[(int)kind];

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
