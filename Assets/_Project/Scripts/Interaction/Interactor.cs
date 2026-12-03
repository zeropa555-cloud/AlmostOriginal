// ============================================================================
// Almost Original: Fake & Flip Simulator · Interactor.cs
// Mekanik: Kameranın baktığı yere ışın atar; etkileşilebilir nesnede E/F/G eylemlerinin yazısını
//          gösterir ve çalıştırır; eldeki eşyayı tutar.
// Neden:   Tüm etkileşimler tek yerden: yeni bir eylem eklemek için sadece arayüzü (interface)
//          uygulayan bir component yeterli.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Kameranın baktığı yere ışın atar, IInteractable bulursa yazıyı gösterir, E'ye basılınca çalıştırır.
    /// Eldeki eşyayı da tutar (tek eşya). Sıcak yol: karede 1 raycast, tahsis yok.
    /// </summary>
    public sealed class Interactor : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [Tooltip("Eşyanın elde durduğu nokta (kameranın alt nesnesi).")]
        [SerializeField] private Transform holdPoint;
        [SerializeField] private InteractionPromptUI promptUI;
        [SerializeField] private float reachM = 2.5f;
        [Tooltip("Tam isabet olmazsa bu yarıçapta yakındaki eşya da sayılır (ince eşyalar için).")]
        [SerializeField] private float aimAssistRadiusM = 0.12f;

        private const string DropPrompt = "[E]  Bırak     [Q]  İncele";
        private const string PlacePrompt = "[E]  Yerleştir     [R]  Döndür     [Q]  İncele";

        private Collider _lastCollider;
        private IInteractable _cachedForLast;
        private static readonly ISecondaryInteractable[] NoSecondaries = new ISecondaryInteractable[0];
        private ISecondaryInteractable[] _cachedSecondariesForLast = NoSecondaries;
        private IInteractable _target;
        private ISecondaryInteractable[] _secondaries = NoSecondaries;
        private ITertiaryInteractable _cachedTertiaryForLast;
        private ITertiaryInteractable _tertiary;
        private string _lastTertiary;
        private string _lastPrimary;
        private string _lastSecondary;
        private string _combinedPrompt;
        private string _shownPrompt;
        private PlacementController _placement;

        public Transform HoldPoint => holdPoint;
        public Transform ViewTransform => viewCamera != null ? viewCamera.transform : null;
        public Pickup Held { get; private set; }
        public Collider PlayerCollider { get; private set; }

        private void Awake()
        {
            PlayerCollider = GetComponentInParent<CharacterController>();
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (promptUI == null) promptUI = FindAnyObjectByType<InteractionPromptUI>();
            if (viewCamera != null) HeldItemOverlay.Setup(viewCamera);
            _placement = GetComponent<PlacementController>();
            if (_placement == null) _placement = gameObject.AddComponent<PlacementController>();
            if (viewCamera == null || holdPoint == null)
            {
                Debug.LogError("[Interactor] viewCamera veya holdPoint eksik; etkileşim kapalı.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool pressed = keyboard != null && keyboard.eKey.wasPressedThisFrame && locked;
            bool secondaryPressed = keyboard != null && keyboard.fKey.wasPressedThisFrame && locked;
            bool tertiaryPressed = keyboard != null && keyboard.gKey.wasPressedThisFrame && locked;

            if (Held != null)
            {
                if (keyboard != null && keyboard.qKey.wasPressedThisFrame && locked)
                {
                    _placement.End(); // Hayalet önizleme inceleme sırasında görünmesin.
                    ShowPrompt(null);
                    ItemInspect.Get().Begin(Held, this);
                    return;
                }
                IHeldUse use = FindHeldUse();
                if (use != null && secondaryPressed)
                {
                    _placement.End();
                    ShowPrompt(null);
                    use.UseWithHeld(this);
                    return;
                }
                bool canPlace = _placement.UpdatePreview(viewCamera, keyboard, Mouse.current);
                ShowPrompt(Compose(canPlace ? PlacePrompt : DropPrompt, use != null ? use.HeldPrompt : _heldBlocked, null));
                if (!pressed) return;
                if (canPlace) _placement.Place();
                else Held.Drop();
                return;
            }

            FindTarget();
            bool available = _target != null && _target.CanInteract(this);
            ISecondaryInteractable secondary = FirstAvailableSecondary();
            bool tertiaryAvailable = _tertiary != null && _tertiary.CanTertiary(this);
            ShowPrompt(Compose(available ? _target.Prompt : null, secondary != null ? secondary.SecondaryPrompt : null,
                tertiaryAvailable ? _tertiary.TertiaryPrompt : null));
            if (available && pressed) _target.Interact(this);
            else if (secondary != null && secondaryPressed) secondary.Secondary(this);
            else if (tertiaryAvailable && tertiaryPressed) _tertiary.Tertiary(this);
        }

        // Bir nesnede birden fazla F eylemi olabilir (ör. Yokla, Tamir et); o an yapılabilen ilki seçilir. O(k), k ≤ 3.
        private ISecondaryInteractable FirstAvailableSecondary()
        {
            for (int i = 0; i < _secondaries.Length; i++)
            {
                if (_secondaries[i] != null && _secondaries[i].CanSecondary(this)) return _secondaries[i];
            }
            return null;
        }

        // Yazıları yan yana koyar; birleşik yazı sadece parçalardan biri değişince yeniden oluşur (karede tahsis yok).
        private string Compose(string primary, string secondary, string tertiary)
        {
            int parts = (primary != null ? 1 : 0) + (secondary != null ? 1 : 0) + (tertiary != null ? 1 : 0);
            if (parts == 0) return null;
            if (parts == 1) return primary ?? secondary ?? tertiary;
            if (!ReferenceEquals(primary, _lastPrimary) || !ReferenceEquals(secondary, _lastSecondary) || !ReferenceEquals(tertiary, _lastTertiary))
            {
                _lastPrimary = primary;
                _lastSecondary = secondary;
                _lastTertiary = tertiary;
                _combinedPrompt = Join(Join(primary, secondary), tertiary);
            }
            return _combinedPrompt;
        }

        private static string Join(string a, string b) => a == null ? b : b == null ? a : a + "      " + b;

        /// <summary>Mini oyun gibi tam ekran işlerde yazıyı gizler.</summary>
        public void ClearPrompt() => ShowPrompt(null);

        /// <summary>İnceleme ekranından dönünce: yerleştirme önizlemesini yeniden kur.</summary>
        public void ResumeHolding()
        {
            if (Held != null && _placement != null) _placement.Begin(Held, PlayerCollider);
        }

        private readonly RaycastHit[] _heldHits = new RaycastHit[8];
        private string _heldBlocked;

        // El doluyken bakılan nesnede elindekiyle yapılabilecek iş var mı (ör. kutuya geri koy).
        // Işın önündeki her şeye bakar (kapak, masa, başka eşya araya girse de kutu bulunur). Karede 1 RaycastNonAlloc, N ≤ 8.
        private IHeldUse FindHeldUse()
        {
            _heldBlocked = null;
            Transform cam = viewCamera.transform;
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, _heldHits, reachM,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            IHeldUse best = null; float bestD = float.MaxValue;
            string blocked = null; float blockedD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider c = _heldHits[i].collider;
                if (c == null) continue;
                if (Held != null && c.transform.IsChildOf(Held.transform)) continue;
                IHeldUse use = c.GetComponentInParent<IHeldUse>();
                if (use == null) continue;
                float d = _heldHits[i].distance;
                if (use.CanUseWithHeld(this)) { if (d < bestD) { bestD = d; best = use; } }
                else if (d < blockedD) { string r = use.HeldBlockedReason(this); if (r != null) { blockedD = d; blocked = r; } }
            }
            if (best == null) _heldBlocked = blocked;
            return best;
        }

        private void FindTarget()
        {
            Transform cam = viewCamera.transform;
            Collider hitCollider = null;

            // 1) Tam isabet. 2) Değmediyse ince eşyalar (telefon, şişe) için kalın ışın.
            if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, reachM,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                hitCollider = hit.collider;
            }
            if ((hitCollider == null || ResolveTarget(hitCollider) == null) &&
                Physics.SphereCast(cam.position, aimAssistRadiusM, cam.forward, out RaycastHit wide, reachM,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                ResolveTarget(wide.collider) != null)
            {
                hitCollider = wide.collider;
            }

            if (hitCollider == null)
            {
                _lastCollider = null;
                _target = null;
                _secondaries = NoSecondaries;
                _tertiary = null;
                return;
            }
            _target = ResolveTarget(hitCollider);
            _secondaries = _cachedSecondariesForLast;
            _tertiary = _cachedTertiaryForLast;
        }

        // Aynı collider için GetComponentInParent tekrarlanmaz (karede tahsis yok).
        private IInteractable ResolveTarget(Collider collider)
        {
            if (collider == _lastCollider) return _cachedForLast;
            _lastCollider = collider;
            _cachedForLast = collider.GetComponentInParent<IInteractable>();
            _cachedSecondariesForLast = collider.GetComponentsInParent<ISecondaryInteractable>(); // Sadece hedef değişince.
            _cachedTertiaryForLast = collider.GetComponentInParent<ITertiaryInteractable>();
            return _cachedForLast;
        }

        private void ShowPrompt(string text)
        {
            if (ReferenceEquals(text, _shownPrompt)) return; // Yazı sadece değişince güncellenir.
            _shownPrompt = text;
            if (promptUI == null) return;
            if (text == null) promptUI.Hide();
            else promptUI.Show(text);
        }

        internal void SetHeld(Pickup pickup)
        {
            Held = pickup;
            if (_placement != null)
            {
                if (pickup != null) _placement.Begin(pickup, PlayerCollider);
                else _placement.End();
            }
            _lastCollider = null; // Bırakınca hedef yeniden aransın.
            _cachedForLast = null;
            _cachedSecondariesForLast = NoSecondaries;
            _cachedTertiaryForLast = null;
            _target = null;
            _secondaries = NoSecondaries;
            _tertiary = null;
        }
    }
}
