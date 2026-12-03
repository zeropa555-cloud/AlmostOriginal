// ============================================================================
// Almost Original: Fake & Flip Simulator · FakeProductionStation.cs
// Mekanik: Çakma üretim noktası (tezgâhın alet panosu): [E] ile çakma üretim ekranını açar.
// Neden:   Çakma üretimine atölyenin içinde fiziksel bir giriş noktası vermek için.
// ============================================================================

using AlmostOriginal.Interaction;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Çakma üretim noktası (tamir tezgâhının alet panosu). Bakıp [E] ile çakma üretim ekranını açar.
    /// Üretilen ürün spawnPoint'te (tezgâhın üstünde) belirir.
    /// </summary>
    public sealed class FakeProductionStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform spawnPoint;

        private const string PromptText = "[E]  Çakma üret";
        private FakeMinigame _minigame;

        public string Prompt => PromptText;
        public Transform SpawnPoint => spawnPoint != null ? spawnPoint : transform;

        private void Start()
        {
            _minigame = FindAnyObjectByType<FakeMinigame>();
            if (_minigame == null) Debug.LogError("[FakeProductionStation] FakeMinigame bulunamadı; sahneyi kurucuyla güncelle.", this);
        }

        public bool CanInteract(Interactor interactor) => _minigame != null && !_minigame.IsOpen && interactor.Held == null;

        public void Interact(Interactor interactor) => _minigame.Begin(this);
    }
}
