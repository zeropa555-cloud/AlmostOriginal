// ============================================================================
// Almost Original: Fake & Flip Simulator · FirstPersonController.cs
// Mekanik: Birinci şahıs hareket: WASD, fare ile bakış, Shift koşma, Ctrl eğilme, Space zıplama.
// Neden:   Tek sorumluluk: gövdeyi ve kamerayı hareket ettirmek; her karede tahsis yok.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;

namespace AlmostOriginal.Player
{
    /// <summary>
    /// Birinci şahıs hareket: WASD yürüme, fare ile bakış, Shift koşma, Ctrl eğilme, Space zıplama.
    /// Tek sorumluluk: oyuncu gövdesini ve kamera açısını hareket ettirmek.
    /// Sıcak yol (Update): tahsis yok, karmaşıklık O(1).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("Bağlantılar")]
        [Tooltip("Kamerayı taşıyan alt nesne (göz hizası).")]
        [SerializeField] private Transform cameraRoot;

        [Header("Hız (m/sn)")]
        [SerializeField] private float walkSpeedMps = 3.5f;
        [SerializeField] private float sprintSpeedMps = 6f;
        [SerializeField] private float crouchSpeedMps = 1.8f;
        [SerializeField] private float accelerationMps2 = 25f;

        [Header("Bakış")]
        [Tooltip("Piksel başına derece.")]
        [SerializeField] private float lookSensitivityDegPerPixel = 0.08f;
        [SerializeField] private float maxPitchDeg = 85f;

        [Header("Zıplama ve yerçekimi")]
        [SerializeField] private float jumpHeightM = 0.9f;
        [SerializeField] private float gravityMps2 = -20f;

        [Header("Boy (m)")]
        [SerializeField] private float standHeightM = 1.8f;
        [SerializeField] private float crouchHeightM = 1.1f;
        [Tooltip("Göz, kafa tepesinin bu kadar altında durur.")]
        [SerializeField] private float eyeBelowTopM = 0.15f;
        [SerializeField] private float crouchLerpSpeed = 10f;

        private const float GroundedStickVelocityMps = -2f;
        private const float HeadroomMarginM = 0.05f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocityMps;
        private float _pitchDeg;
        private float _currentHeightM;
        private bool _wantsCrouch;

        /// <summary>Başka sistemler (ör. pazarlık ekranı) hareketi geçici olarak kilitleyebilir.</summary>
        public bool InputLocked { get; set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _currentHeightM = standHeightM;
            ApplyHeight(_currentHeightM);
            if (cameraRoot == null)
            {
                Debug.LogError("[FirstPersonController] cameraRoot atanmadı; bakış çalışmaz.", this);
            }
        }

        private void OnEnable() => LockCursor(true);

        private void OnDisable() => LockCursor(false);

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null)
            {
                return; // Klavye/fare yoksa (ör. sadece gamepad) sessizce bekle; ileride gamepad eklenecek.
            }

            HandleCursor(keyboard, mouse);
            bool canControl = !InputLocked && Cursor.lockState == CursorLockMode.Locked;

            if (canControl)
            {
                Look(mouse.delta.ReadValue());
            }

            _wantsCrouch = canControl && keyboard.leftCtrlKey.isPressed;
            UpdateHeight();
            Move(keyboard, canControl);
        }

        private void HandleCursor(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                LockCursor(false);
            }
            else if (!InputLocked && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                LockCursor(true);
            }
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Look(Vector2 mouseDeltaPx)
        {
            float sensitivity = lookSensitivityDegPerPixel * AlmostOriginal.Menu.GameSettings.MouseScale; // Ayarlar menüsü.
            float yawDeg = mouseDeltaPx.x * sensitivity;
            _pitchDeg = Mathf.Clamp(_pitchDeg - mouseDeltaPx.y * sensitivity, -maxPitchDeg, maxPitchDeg);
            transform.Rotate(0f, yawDeg, 0f, Space.Self);
            if (cameraRoot != null)
            {
                cameraRoot.localRotation = Quaternion.Euler(_pitchDeg, 0f, 0f);
            }
        }

        private void Move(Keyboard keyboard, bool canControl)
        {
            Vector2 input = Vector2.zero;
            if (canControl)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                input = Vector2.ClampMagnitude(input, 1f);
            }

            bool crouching = _currentHeightM < standHeightM - HeadroomMarginM;
            bool sprinting = canControl && !crouching && keyboard.leftShiftKey.isPressed && input.y > 0f;
            float speed = crouching ? crouchSpeedMps : sprinting ? sprintSpeedMps : walkSpeedMps;

            Vector3 target = (transform.right * input.x + transform.forward * input.y) * speed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, target, accelerationMps2 * Time.deltaTime);

            if (_controller.isGrounded)
            {
                if (_verticalVelocityMps < 0f) _verticalVelocityMps = GroundedStickVelocityMps;
                if (canControl && !crouching && keyboard.spaceKey.wasPressedThisFrame)
                {
                    _verticalVelocityMps = Mathf.Sqrt(jumpHeightM * -2f * gravityMps2);
                }
            }
            _verticalVelocityMps += gravityMps2 * Time.deltaTime;

            Vector3 velocity = _horizontalVelocity;
            velocity.y = _verticalVelocityMps;
            _controller.Move(velocity * Time.deltaTime);
        }

        private void UpdateHeight()
        {
            float targetHeight = _wantsCrouch || !HasHeadroomToStand() ? crouchHeightM : standHeightM;
            if (Mathf.Approximately(_currentHeightM, targetHeight)) return;
            _currentHeightM = Mathf.MoveTowards(_currentHeightM, targetHeight, crouchLerpSpeed * Time.deltaTime);
            ApplyHeight(_currentHeightM);
        }

        private bool HasHeadroomToStand()
        {
            if (_currentHeightM >= standHeightM - HeadroomMarginM) return true;
            Vector3 top = transform.position + Vector3.up * (_currentHeightM - _controller.radius);
            float distance = standHeightM - _currentHeightM;
            return !Physics.SphereCast(top, _controller.radius * 0.9f, Vector3.up, out _, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ApplyHeight(float heightM)
        {
            _controller.height = heightM;
            _controller.center = new Vector3(0f, heightM * 0.5f, 0f);
            if (cameraRoot != null)
            {
                cameraRoot.localPosition = new Vector3(0f, heightM - eyeBelowTopM, 0f);
            }
        }
    }
}
