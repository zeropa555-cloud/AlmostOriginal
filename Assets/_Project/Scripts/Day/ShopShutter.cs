// ============================================================================
// Almost Original: Fake & Flip Simulator · ShopShutter.cs
// Mekanik: Kapıdaki kepenk düğmesi: günü bitirir.
// Neden:   Oyuncunun günü kendi bitirebilmesi için; saati beklemek zorunda kalmasın.
// ============================================================================

using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Day
{
    /// <summary>Kapının yanındaki kepenk düğmesi: [E] ile dükkânı kapatıp günü bitirir.</summary>
    public sealed class ShopShutter : MonoBehaviour, IInteractable
    {
        private const string PromptText = "[E]  Dükkânı kapat (günü bitir)";
        private DayCycle _day;

        public string Prompt => PromptText;

        private void Start()
        {
            _day = FindAnyObjectByType<DayCycle>();
            if (_day == null) Debug.LogError("[ShopShutter] DayCycle bulunamadı; sahneyi kurucuyla güncelle.", this);
        }

        public bool CanInteract(Interactor interactor) => _day != null && !_day.SummaryOpen;

        public void Interact(Interactor interactor) => _day.EndDay("Dükkânı kapattın.");
    }
}
