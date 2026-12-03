// ============================================================================
// Almost Original: Fake & Flip Simulator · MarketComputer.cs
// Mekanik: Atölyedeki bilgisayar: online ilan ekranını açar, gelen teklif sayısını gösterir.
// Neden:   İlanlara dünyanın içinden, fiziksel bir nesneyle erişmek için.
// ============================================================================

using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Market
{
    /// <summary>Atölyedeki bilgisayar: [E] ile online ilan ekranını açar.</summary>
    public sealed class MarketComputer : MonoBehaviour, IInteractable
    {
        private const string PromptText = "[E]  Bilgisayar: online ilanlar";
        private Marketplace _market;
        private int _shownCount = -1;
        private string _prompt = PromptText;

        // Yazı sadece teklif sayısı değişince yeniden oluşur (karede tahsis yok).
        public string Prompt
        {
            get
            {
                int count = _market != null ? _market.PendingOffers : 0;
                if (count != _shownCount)
                {
                    _shownCount = count;
                    _prompt = count > 0 ? PromptText + "   (" + count + " yeni teklif)" : PromptText;
                }
                return _prompt;
            }
        }

        private void Start()
        {
            _market = FindAnyObjectByType<Marketplace>();
            if (_market == null) Debug.LogError("[MarketComputer] Marketplace bulunamadı; sahneyi kurucuyla güncelle.", this);
        }

        public bool CanInteract(Interactor interactor) => _market != null && !_market.IsOpen && interactor.Held == null;

        public void Interact(Interactor interactor) => _market.Open(transform);
    }
}
