// ============================================================================
// Almost Original: Fake & Flip Simulator · MoneyHUD.cs
// Mekanik: Ekrandaki para göstergesi; cüzdan değişince güncellenir.
// Neden:   Oyuncu her an ne kadar parası olduğunu görsün diye; her karede değil, sadece değişince
//          yazılır.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace AlmostOriginal.Economy
{
    /// <summary>Sağ üstteki para göstergesi. Sadece para değişince güncellenir; para azalınca kısa bir kırmızı yanıp söner.</summary>
    public sealed class MoneyHUD : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Color normalColor = new Color(1f, 0.85f, 0.45f);
        [SerializeField] private Color spendColor = new Color(1f, 0.4f, 0.35f);
        [SerializeField] private Color gainColor = new Color(0.5f, 1f, 0.5f);
        [SerializeField] private float flashSeconds = 0.6f;

        private Wallet _wallet;
        private int _lastBalance;
        private float _flashUntil;

        private void Start()
        {
            _wallet = FindAnyObjectByType<Wallet>();
            if (_wallet == null || label == null)
            {
                Debug.LogError("[MoneyHUD] Wallet ya da label bulunamadı; para gösterilemez.", this);
                enabled = false;
                return;
            }
            _wallet.Changed += OnChanged;
            _lastBalance = _wallet.Balance;
            label.text = MoneyFormat.Format(_lastBalance);
            label.color = normalColor;
        }

        private void OnDestroy()
        {
            if (_wallet != null) _wallet.Changed -= OnChanged;
        }

        private void OnChanged(int balance)
        {
            if (label == null) return;
            label.text = MoneyFormat.Format(balance);
            label.color = balance < _lastBalance ? spendColor : gainColor;
            _lastBalance = balance;
            _flashUntil = Time.unscaledTime + flashSeconds;
        }

        private void Update()
        {
            if (_flashUntil > 0f && Time.unscaledTime >= _flashUntil)
            {
                label.color = normalColor;
                _flashUntil = 0f;
            }
        }
    }
}
