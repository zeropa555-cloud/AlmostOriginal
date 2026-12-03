// ============================================================================
// Almost Original: Fake & Flip Simulator · Pickup.cs
// Mekanik: Elle alınıp taşınabilen eşya: taşırken fizik kapanır, eşya ayrı kamerayla en önde
//          çizilir.
// Neden:   Taşınan eşyanın titrememesi ve duvarlara girip kaybolmaması için (FPS oyunlarının
//          yöntemi).
// ============================================================================

using UnityEngine;

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Elle alınıp taşınabilen eşya.
    /// Taşırken fizik kapanır ve eşya kamerayla aynı karede (LateUpdate) elde tutulur: titremez.
    /// Eldeyken ayrı bir kamerayla en önde çizilir (HeldItemOverlay), duvara girse de görünür kalır.
    /// Sıcak yol (LateUpdate, sadece eldeyken): O(1), tahsis yok.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Pickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string displayName = "Eşya";

        private Rigidbody _body;
        private Collider[] _colliders;
        private Interactor _holder;
        private string _prompt;
        private RigidbodyInterpolation _savedInterpolation;
        private IPurchaseGate _gate;
        private Renderer[] _renderers;
        private int[] _savedLayers;

        public string Prompt => _gate != null && _gate.Active ? _gate.Prompt : _prompt;
        public Rigidbody Body => _body;
        public string DisplayName => displayName;
        public bool IsHeld => _holder != null;

        /// <summary>Eşya dik dururken (dönüşü sıfır) collider kutusunun merkezi, pozisyona göre.</summary>
        public Vector3 UprightCenterOffset { get; private set; }

        /// <summary>Eşya dik dururken collider kutusunun yarı boyutları.</summary>
        public Vector3 UprightExtents { get; private set; } = Vector3.one * 0.1f;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _colliders = GetComponentsInChildren<Collider>();
            _renderers = GetComponentsInChildren<Renderer>();
            _savedLayers = new int[_renderers.Length];
            MeasureUprightBounds();
            RebuildPrompt();
        }

        private void OnValidate() => RebuildPrompt();

        private void RebuildPrompt() => _prompt = "[E]  Al: " + displayName;

        /// <summary>Eşyanın adını değiştirir (ör. ürün hâli değişince). Sık çağrılmaz; yazı yeniden oluşur.</summary>
        public void SetDisplayName(string newName)
        {
            if (displayName == newName) return;
            displayName = newName;
            RebuildPrompt();
        }

        public bool CanInteract(Interactor interactor) => !IsHeld && interactor.Held == null;

        /// <summary>Satıcının ürünü gibi, almadan önce ödenmesi gereken eşyalar için.</summary>
        public void SetPurchaseGate(IPurchaseGate gate) => _gate = gate;

        public void Interact(Interactor interactor)
        {
            if (_gate != null && _gate.Active)
            {
                if (!_gate.TryPurchase(interactor)) return; // Paran yetmiyor: eşya yerinde kalır.
                _gate = null;
            }
            _holder = interactor;
            _savedInterpolation = _body.interpolation;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.interpolation = RigidbodyInterpolation.None; // Eldeyken konumu biz veriyoruz.
            _body.isKinematic = true;
            SetCollidersEnabled(false); // Eldeyken başka eşyalara çarpıp itmesin.
            SetHeldLayer(true); // Ayrı kamerayla en önde çizilsin.
            interactor.SetHeld(this);
            FollowHand(); // İlk karede de doğru yerde görünsün.
        }

        public void Drop()
        {
            if (_holder == null) return;
            Interactor holder = _holder;
            _holder = null;
            SetHeldLayer(false);
            SetCollidersEnabled(true);
            _body.isKinematic = false;
            _body.interpolation = _savedInterpolation;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            // Kinematikten çıkan gövde uykuda kalabiliyor; uyandırmazsak havada asılı kalır (yerleştirmedeki boşluk).
            _body.WakeUp();
            holder.SetHeld(null);
        }

        /// <summary>Eşyayı verilen yere dik ve hareketsiz koyar (yerleştirme).</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            if (_holder == null) return;
            transform.SetPositionAndRotation(position, rotation);
            _body.position = position;
            _body.rotation = rotation;
            Drop();
        }

        // Kamera Update'te döndükten sonra çalışır; eşya kamerayla aynı karede hareket eder.
        /// <summary>İnceleme ekranı eşyayı kendisi tutarken ele bağlı kalmasın.</summary>
        public bool SuspendFollow { get; set; }

        private void LateUpdate()
        {
            if (_holder != null && !SuspendFollow) FollowHand();
        }

        private void FollowHand()
        {
            Transform hold = _holder.HoldPoint;
            if (hold == null) { Drop(); return; }
            transform.SetPositionAndRotation(hold.position, hold.rotation);
        }

        private void SetHeldLayer(bool held)
        {
            int heldLayer = HeldItemOverlay.LayerIndex;
            if (heldLayer < 0) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;
                if (held)
                {
                    _savedLayers[i] = r.gameObject.layer;
                    r.gameObject.layer = heldLayer;
                }
                else
                {
                    r.gameObject.layer = _savedLayers[i];
                }
            }
        }

        private void SetCollidersEnabled(bool on)
        {
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = on;
            }
        }

        // Bir kez çalışır: yerleştirme önizlemesi eşyanın tabanını yüzeye oturtmak için bu ölçüyü kullanır.
        private void MeasureUprightBounds()
        {
            Quaternion saved = transform.rotation;
            transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();

            bool has = false;
            Bounds bounds = default;
            for (int i = 0; i < _colliders.Length; i++)
            {
                Collider c = _colliders[i];
                if (c == null || c.isTrigger) continue;
                if (!has) { bounds = c.bounds; has = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (has)
            {
                UprightCenterOffset = bounds.center - transform.position;
                UprightExtents = bounds.extents;
            }
            else
            {
                Debug.LogWarning("[Pickup] Collider yok; yerleştirme varsayılan ölçüyle çalışır.", this);
            }

            transform.rotation = saved;
            Physics.SyncTransforms();
        }

        private void OnDisable()
        {
            if (_holder != null) Drop(); // Eşya yok olursa el boş kalsın.
        }
    }
}
