// ============================================================================
// Almost Original: Fake & Flip Simulator · InteractionPromptUI.cs
// Mekanik: Etkileşim yazısı kutusu (E/F/G seçenekleri).
// Neden:   Uzun yazıların (satın alma + yoklama yüzdeleri) kesilmeden görünmesi için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace AlmostOriginal.Interaction
{
    /// <summary>Ekran ortasındaki nişangâh ve altındaki "[E] Al" yazısı.</summary>
    public sealed class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Image crosshair;
        [SerializeField] private Color idleCrosshair = new Color(1f, 1f, 1f, 0.6f);
        [SerializeField] private Color activeCrosshair = new Color(1f, 0.62f, 0.2f, 1f);

        private void Awake()
        {
            // Uzun yazılar (ör. satın alma + yoklama yüzdeleri) kesilmesin: yazı kutunun dışına taşabilir, ortalı kalır.
            if (label != null)
            {
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }
            Hide();
        }

        public void Show(string text)
        {
            if (label != null)
            {
                label.text = text;
                label.enabled = true;
            }
            if (crosshair != null) crosshair.color = activeCrosshair;
        }

        public void Hide()
        {
            if (label != null) label.enabled = false;
            if (crosshair != null) crosshair.color = idleCrosshair;
        }
    }
}
