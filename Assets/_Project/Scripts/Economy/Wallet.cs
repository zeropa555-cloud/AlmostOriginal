// ============================================================================
// Almost Original: Fake & Flip Simulator · Wallet.cs
// Mekanik: Oyuncunun parası: sadece TrySpend / Add ile değişir, değişince olay yayınlanır.
// Neden:   Paranın tek kapıdan geçmesi hataları önler; arayüz ve gün sayaçları olayı dinleyerek
//          güncellenir.
// ============================================================================

using System;
using UnityEngine;

namespace AlmostOriginal.Economy
{
    /// <summary>
    /// Oyuncunun parası. Para sadece TrySpend / Add ile değişir; değişince Changed olayı yayınlanır.
    /// </summary>
    public sealed class Wallet : MonoBehaviour
    {
        [SerializeField] private int startingBalance = 5000;

        public int Balance { get; private set; }

        /// <summary>Yeni bakiye ile çağrılır.</summary>
        public event Action<int> Changed;

        private void Awake() => Balance = Mathf.Max(0, startingBalance);

        public bool CanAfford(int amount) => amount >= 0 && amount <= Balance;

        public bool TrySpend(int amount)
        {
            if (!CanAfford(amount)) return false;
            Balance -= amount;
            Changed?.Invoke(Balance);
            return true;
        }

        public void Add(int amount)
        {
            if (amount <= 0)
            {
                Debug.LogWarning($"[Wallet] Geçersiz miktar eklenmeye çalışıldı: {amount}", this);
                return;
            }
            Balance += amount;
            Changed?.Invoke(Balance);
        }
    }
}
