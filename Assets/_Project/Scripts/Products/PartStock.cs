// ============================================================================
// Almost Original: Fake & Flip Simulator · PartStock.cs
// Mekanik: Parça stoğu: sökülen parçalar burada durur, tamirde kullanılır; orijinal ve sahte parça
//          ayrı sayılır.
// Neden:   Hurda ürünü sökmenin bir anlamı olsun: parçası başka ürünü tamir eder.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Parça stoğu: sökülen parçalar burada durur, tamirde "Değiştir" adımında kullanılır.
    /// Parça hangi ürüne aitse sadece ona takılır (ör. Kayısı Fon bataryası sadece Kayısı Fon'a).
    /// Orijinal ve sahte parça ayrı sayılır. Prototip: kayıt yok, oyun kapanınca sıfırlanır.
    /// </summary>
    public static class PartStock
    {
        public readonly struct Entry
        {
            public readonly ProductData Product;
            public readonly string PartName;
            public readonly bool Fake;
            public readonly int Count;

            public Entry(ProductData product, string partName, bool fake, int count)
            {
                Product = product;
                PartName = partName;
                Fake = fake;
                Count = count;
            }
        }

        private readonly struct Key : IEquatable<Key>
        {
            public readonly ProductData Product;
            public readonly string PartName;
            public readonly bool Fake;

            public Key(ProductData product, string partName, bool fake)
            {
                Product = product;
                PartName = partName;
                Fake = fake;
            }

            public bool Equals(Key other) => Product == other.Product && PartName == other.PartName && Fake == other.Fake;
            public override bool Equals(object obj) => obj is Key other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Product != null ? Product.GetHashCode() : 0, PartName, Fake);
        }

        private static readonly Dictionary<Key, int> Counts = new Dictionary<Key, int>(32);

        /// <summary>Stok değişince (envanter yazısını yenilemek için).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Counts.Clear();
            Changed = null;
        }

        /// <summary>Ana menüden yeni oyun: stok boşalır.</summary>
        public static void ResetForNewGame() => ResetStatics();

        public static int Count(ProductData product, string partName, bool fake) =>
            Counts.TryGetValue(new Key(product, partName, fake), out int n) ? n : 0;

        public static void Add(ProductData product, string partName, bool fake)
        {
            if (product == null || string.IsNullOrEmpty(partName)) return;
            var key = new Key(product, partName, fake);
            Counts.TryGetValue(key, out int n);
            Counts[key] = n + 1;
            Changed?.Invoke();
        }

        public static bool TryTake(ProductData product, string partName, bool fake)
        {
            var key = new Key(product, partName, fake);
            if (!Counts.TryGetValue(key, out int n) || n <= 0) return false;
            if (n == 1) Counts.Remove(key);
            else Counts[key] = n - 1;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Envanter listesi için. O(stok çeşidi); sadece envanter açıkken çağrılır.</summary>
        public static void CopyTo(List<Entry> results)
        {
            results.Clear();
            foreach (KeyValuePair<Key, int> pair in Counts)
                results.Add(new Entry(pair.Key.Product, pair.Key.PartName, pair.Key.Fake, pair.Value));
        }
    }
}
