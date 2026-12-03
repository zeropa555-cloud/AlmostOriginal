// ============================================================================
// Almost Original: Fake & Flip Simulator · PickupTruck.cs
// Mekanik: Kamyonet: [E] ile bin, WASD sür, Boşluk fren; WheelCollider ile gerçek teker fiziği,
//          kasada yük taşıma.
// Neden:   Bit pazarından mal getirmek oyunun bir parçası; sürüşün eğlenceli ama devrilmeyen olması
//          için denge ayarları.
// ============================================================================

using System.Collections.Generic;
using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlmostOriginal.Vehicle
{
    /// <summary>
    /// Kamyonet v0 (prototip): [E] ile bin, WASD sür, Boşluk fren, [E] ile in.
    /// Gerçek teker fiziği (WheelCollider): süspansiyon, ağırlık aktarımı, virajda yatma, arkadan itiş, el freninde drift.
    /// Denge çubuğu ve düşük ağırlık merkeziyle kolay devrilmez; ters dönerse birkaç saniye sonra kendini düzeltir.
    /// Kamera fareyle aracın etrafında döner, bırakınca arkasına geçer, hızla görüş açısı genişler; tekerler fiziğe göre döner.
    /// Kasa (bagaj): arkadaki açık kasadaki ürünler fizikle serbest: araç hızlandıkça, frenledikçe, döndükçe kayar ve seker.
    /// Sürerken kasanın etrafında görünmez bir file açılır ki ürünler yola düşmesin.
    /// Kare başına iş: sürerken giriş okuma + hız; kasa taraması sadece bin/in anında (OverlapBoxNonAlloc).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PickupTruck : MonoBehaviour, IInteractable
    {
        [Header("Sürüş (gerçek teker fiziği: WheelCollider)")]
        [SerializeField] private float maxSpeedMps = 18f;
        [SerializeField] private float reverseSpeedMps = 6f;
        [Tooltip("Arka tekerlere giden motor torku (Nm, teker başı).")]
        [SerializeField] private float motorTorque = 900f;
        [SerializeField] private float brakeTorque = 2500f;
        [SerializeField] private float handbrakeTorque = 4000f;
        [Tooltip("Dururken / tam hızda en fazla direksiyon açısı (derece).")]
        [SerializeField] private float maxSteerLowSpeed = 32f;
        [SerializeField] private float maxSteerHighSpeed = 12f;
        [Tooltip("Direksiyonun tam kırılma süresi (saniye).")]
        [SerializeField] private float steerResponseSec = 0.25f;

        [Header("Süspansiyon")]
        [SerializeField] private float wheelRadiusM = 0.38f;
        [SerializeField] private float suspensionDistanceM = 0.25f;
        [SerializeField] private float spring = 38000f;
        [SerializeField] private float damper = 4200f;
        [Tooltip("Virajda devrilmeyi azaltan denge çubuğu kuvveti.")]
        [SerializeField] private float antiRoll = 9000f;
        [SerializeField] private float downforce = 40f;
        [Tooltip("El freninde arka tekerlerin yan tutuşu (drift).")]
        [SerializeField] private float handbrakeSideGrip = 0.45f;

        [Header("Kamera (fareyle döner)")]
        [SerializeField] private float cameraDistanceM = 7f;
        [SerializeField] private float cameraHeightM = 1.8f;
        [SerializeField] private float mouseSensitivity = 0.12f;
        [Tooltip("Fare bırakılınca kamera bu süreden sonra aracın arkasına döner (saniye).")]
        [SerializeField] private float recenterDelaySec = 1.5f;
        [SerializeField] private float baseFov = 62f;
        [SerializeField] private float fastFov = 74f;

        [Header("Parçalar")]
        [SerializeField] private Transform cameraPoint;
        [SerializeField] private Transform exitPoint;
        [Tooltip("Kasanın iç hacmi (yerel ölçü): ortası ve yarı boyutu.")]
        [SerializeField] private Vector3 cargoCenter = new Vector3(0f, 1.0f, -1.2f);
        [SerializeField] private Vector3 cargoHalfExtents = new Vector3(0.8f, 0.45f, 0.9f);

        private const string EnterPrompt = "[E]  Kamyonete bin";

        private Rigidbody _body;
        private FirstPersonController _player;
        private CharacterController _playerController;
        private Interactor _interactor;
        private Transform _camera;
        private Transform _cameraParent;
        private Vector3 _cameraLocalPos;
        private Quaternion _cameraLocalRot;
        private float _speed;
        private float _steer;
        private int _enteredFrame = -1;
        private Transform _rig;
        private Camera _cam;
        private float _camYaw, _camPitch = 12f;
        private float _lastMouseTime;
        private float _savedFov;
        private Vector3 _rigVelocity;
        private readonly List<Transform> _frontWheels = new List<Transform>(2);
        private readonly List<Transform> _allWheels = new List<Transform>(4);
        private readonly List<WheelCollider> _colliders = new List<WheelCollider>(4);
        private readonly List<bool> _isFront = new List<bool>(4);
        private WheelCollider _frontLeft, _frontRight, _rearLeft, _rearRight;
        private float _flippedTime;
        private readonly RaycastHit[] _camHits = new RaycastHit[8];
        private readonly Collider[] _overlap = new Collider[32];
        private readonly List<Rigidbody> _cargo = new List<Rigidbody>(16);
        private readonly List<RigidbodyInterpolation> _cargoInterp = new List<RigidbodyInterpolation>(16);
        private readonly List<CollisionDetectionMode> _cargoCollision = new List<CollisionDetectionMode>(16);
        private readonly List<Collider> _cargoNet = new List<Collider>(4);

        public bool IsDriving { get; private set; }
        /// <summary>Sürerken kasadaki ürün sayısı (binince sayılır). Yön oku bununla eve dönüşü gösterir.</summary>
        public int CargoCount => _cargo.Count;
        public string Prompt => EnterPrompt;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.constraints = RigidbodyConstraints.None;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.centerOfMass = new Vector3(0f, 0.2f, 0.2f); // Düşük ağırlık merkezi: kolay devrilmesin.
            _player = FindAnyObjectByType<FirstPersonController>();
            if (_player != null) _playerController = _player.GetComponent<CharacterController>();
            _interactor = FindAnyObjectByType<Interactor>();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform c = transform.GetChild(i);
                if (c.name != "Teker") continue;
                _allWheels.Add(c);
                if (c.localPosition.z > 0f) _frontWheels.Add(c);
            }
            BuildWheelColliders();
            BuildCargoNet();
            _rig = new GameObject("Kamyonet_KameraRig").transform; // Araca bağlı değil: yumuşak takip eder.
            if (GetComponent<TruckNavArrow>() == null) gameObject.AddComponent<TruckNavArrow>(); // Bit pazarı / atölye yön oku.
        }

        private void OnDestroy()
        {
            if (_rig != null) Destroy(_rig.gameObject);
        }

        public bool CanInteract(Interactor interactor) => !IsDriving && interactor.Held == null && _player != null;

        public void Interact(Interactor interactor) => Enter();

        // ---------------- Bin / in ----------------

        private void Enter()
        {
            if (IsDriving || cameraPoint == null) return;
            IsDriving = true;
            _enteredFrame = Time.frameCount;
            _speed = 0f;
            for (int i = 0; i < _colliders.Count; i++) _colliders[i].brakeTorque = 0f;

            _camera = _interactor != null ? _interactor.ViewTransform : Camera.main.transform;
            _cam = _camera.GetComponent<Camera>();
            _cameraParent = _camera.parent;
            _cameraLocalPos = _camera.localPosition;
            _cameraLocalRot = _camera.localRotation;
            if (_cam != null) _savedFov = _cam.fieldOfView;
            _camYaw = transform.eulerAngles.y;
            _camPitch = 12f;
            _rig.position = transform.position + Vector3.up * cameraHeightM;
            _rigVelocity = Vector3.zero;
            _camera.SetParent(_rig, false);
            _camera.localRotation = Quaternion.identity;
            _camera.localPosition = new Vector3(0f, 0f, -cameraDistanceM);
            _lastMouseTime = -999f;

            if (_interactor != null)
            {
                _interactor.ClearPrompt();
                _interactor.enabled = false;
            }
            _player.enabled = false;
            if (_playerController != null) _playerController.enabled = false;
            _player.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked; // Oyuncu kapanınca imleç açılır; sürerken gizli kalsın.
            Cursor.visible = false;
            AttachCargo();
        }

        private void Exit()
        {
            if (!IsDriving) return;
            IsDriving = false;
            _speed = 0f;
            for (int i = 0; i < _colliders.Count; i++)
            {
                _colliders[i].motorTorque = 0f;
                _colliders[i].brakeTorque = brakeTorque; // Park freni.
            }
            ReleaseCargo();

            Vector3 exit = exitPoint != null ? exitPoint.position : transform.position - transform.right * 2f;
            _player.gameObject.SetActive(true);
            _player.transform.SetPositionAndRotation(exit, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            if (_playerController != null) _playerController.enabled = true;
            _player.enabled = true;

            _camera.SetParent(_cameraParent, false);
            _camera.localPosition = _cameraLocalPos;
            _camera.localRotation = _cameraLocalRot;
            if (_cam != null) _cam.fieldOfView = _savedFov;
            if (_interactor != null) _interactor.enabled = true;
        }

        // Kasadaki ürünler fizikle serbest kalır: araç hızlanınca, frenleyince, dönünce kasada kayar ve sekerler.
        // Düşmesinler diye sürerken kasanın etrafında görünmez bir file (yüksek duvar) açılır. O(kasadaki collider), ≤ 32.
        private void AttachCargo()
        {
            _cargo.Clear();
            _cargoInterp.Clear();
            _cargoCollision.Clear();
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(cargoCenter), cargoHalfExtents, _overlap,
                transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody rb = _overlap[i].attachedRigidbody;
                if (rb == null || rb == _body || _cargo.Contains(rb)) continue;
                if (rb.GetComponent<Pickup>() == null) continue;
                _cargo.Add(rb);
                _cargoInterp.Add(rb.interpolation);
                _cargoCollision.Add(rb.collisionDetectionMode);
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;           // Kamerada titremesin.
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // Hızda kasanın içinden geçmesin.
                rb.WakeUp();
            }
            SetCargoNet(true);
            if (_cargo.Count > 0) Debug.Log($"[Kamyonet] Kasada {_cargo.Count} ürün.");
        }

        private void ReleaseCargo()
        {
            SetCargoNet(false);
            for (int i = 0; i < _cargo.Count; i++)
            {
                Rigidbody rb = _cargo[i];
                if (rb == null) continue;
                rb.interpolation = _cargoInterp[i];
                rb.collisionDetectionMode = _cargoCollision[i];
            }
            _cargo.Clear();
        }

        // Görünmez file: kasanın dört yanında, kasa kenarından yukarı uzanan collider'lar. Sadece sürerken açık
        // (park hâlinde ürün koyarken engel olmasın).
        private void BuildCargoNet()
        {
            float floorY = cargoCenter.y - cargoHalfExtents.y;
            const float height = 1.1f, thick = 0.06f;
            float midY = floorY + height * 0.5f;
            AddNet(new Vector3(cargoCenter.x - cargoHalfExtents.x - thick, midY, cargoCenter.z), new Vector3(thick, height, cargoHalfExtents.z * 2f));
            AddNet(new Vector3(cargoCenter.x + cargoHalfExtents.x + thick, midY, cargoCenter.z), new Vector3(thick, height, cargoHalfExtents.z * 2f));
            AddNet(new Vector3(cargoCenter.x, midY, cargoCenter.z - cargoHalfExtents.z - thick), new Vector3(cargoHalfExtents.x * 2f, height, thick));
            AddNet(new Vector3(cargoCenter.x, midY, cargoCenter.z + cargoHalfExtents.z + thick), new Vector3(cargoHalfExtents.x * 2f, height, thick));
            SetCargoNet(false);
        }

        private void AddNet(Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject("KasaFilesi");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localCenter;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            _cargoNet.Add(box);
        }

        private void SetCargoNet(bool on)
        {
            for (int i = 0; i < _cargoNet.Count; i++) _cargoNet[i].enabled = on;
        }

        // ---------------- Sürüş ----------------

        private void Update()
        {
            if (!IsDriving) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame && Time.frameCount != _enteredFrame && Mathf.Abs(_speed) < 2f)
                Exit();
        }

        // Her görsel tekerin yerine süspansiyonlu bir WheelCollider kurar (sahneyi yeniden kurmaya gerek kalmaz).
        private void BuildWheelColliders()
        {
            for (int i = 0; i < _allWheels.Count; i++)
            {
                Transform visual = _allWheels[i];
                var go = new GameObject("TekerFizigi");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = visual.localPosition + Vector3.up * (suspensionDistanceM * 0.5f);
                var wc = go.AddComponent<WheelCollider>();
                wc.radius = wheelRadiusM;
                wc.mass = 25f;
                wc.suspensionDistance = suspensionDistanceM;
                wc.forceAppPointDistance = 0.1f;
                JointSpring s = wc.suspensionSpring;
                s.spring = spring;
                s.damper = damper;
                s.targetPosition = 0.5f;
                wc.suspensionSpring = s;
                WheelFrictionCurve side = wc.sidewaysFriction;
                side.stiffness = 1.6f;
                wc.sidewaysFriction = side;
                WheelFrictionCurve fwd = wc.forwardFriction;
                fwd.stiffness = 1.4f;
                wc.forwardFriction = fwd;
                bool front = visual.localPosition.z > 0f;
                bool left = visual.localPosition.x < 0f;
                _colliders.Add(wc);
                _isFront.Add(front);
                if (front && left) _frontLeft = wc;
                else if (front) _frontRight = wc;
                else if (left) _rearLeft = wc;
                else _rearRight = wc;
            }
            // Görsel tekerin collider'ı yok; gövde parçaları yerden yüksekte kalır, aracı tekerler taşır.
        }

        private void FixedUpdate()
        {
            _speed = Vector3.Dot(_body.linearVelocity, transform.forward);
            if (!IsDriving)
            {
                RecoverIfFlipped();
                return;
            }
            Keyboard keyboard = Keyboard.current;
            float throttle = 0f, steerInput = 0f;
            bool handbrake = false;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) throttle += 1f;
                if (keyboard.sKey.isPressed) throttle -= 1f;
                if (keyboard.dKey.isPressed) steerInput += 1f;
                if (keyboard.aKey.isPressed) steerInput -= 1f;
                handbrake = keyboard.spaceKey.isPressed;
            }
            float dt = Time.fixedDeltaTime;
            float speed01 = Mathf.Clamp01(Mathf.Abs(_speed) / maxSpeedMps);

            // Gaz / fren / geri vites: ileri giderken S fren, dururken S geri; geri giderken W fren.
            float motor = 0f, brake = 0f;
            if (throttle > 0f)
            {
                if (_speed < -0.8f) brake = brakeTorque;
                else if (_speed < maxSpeedMps) motor = motorTorque * throttle * (1f - 0.5f * speed01);
            }
            else if (throttle < 0f)
            {
                if (_speed > 0.8f) brake = brakeTorque;
                else if (_speed > -reverseSpeedMps) motor = motorTorque * throttle * 0.7f;
            }
            else brake = 150f; // Motor freni: gaz bırakınca yavaşça durur.

            _steer = Mathf.MoveTowards(_steer, steerInput, dt / Mathf.Max(0.01f, steerResponseSec));
            float steerAngle = _steer * Mathf.Lerp(maxSteerLowSpeed, maxSteerHighSpeed, speed01);

            for (int i = 0; i < _colliders.Count; i++)
            {
                WheelCollider wc = _colliders[i];
                bool front = _isFront[i];
                if (front) wc.steerAngle = steerAngle;
                wc.motorTorque = front ? 0f : motor; // Arkadan itiş.
                wc.brakeTorque = brake + (!front && handbrake ? handbrakeTorque : 0f);
                WheelFrictionCurve side = wc.sidewaysFriction;
                side.stiffness = !front && handbrake ? handbrakeSideGrip : 1.6f;
                wc.sidewaysFriction = side;
            }

            ApplyAntiRoll(_frontLeft, _frontRight);
            ApplyAntiRoll(_rearLeft, _rearRight);
            _body.AddForce(-transform.up * downforce * Mathf.Abs(_speed)); // Hızda yere bassın.
            RecoverIfFlipped();
        }

        // Denge çubuğu: bir taraf çökünce karşı tarafa kuvvet verir, virajda fazla yatmayı ve devrilmeyi azaltır.
        private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            if (left == null || right == null) return;
            float travelL = 1f, travelR = 1f;
            bool groundedL = left.GetGroundHit(out WheelHit hitL);
            if (groundedL) travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;
            bool groundedR = right.GetGroundHit(out WheelHit hitR);
            if (groundedR) travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;
            float force = (travelL - travelR) * antiRoll;
            if (groundedL) _body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (groundedR) _body.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        // Ters dönerse ya da yan yatarsa 2.5 saniye sonra kendini düzeltir (oyun takılmasın).
        private void RecoverIfFlipped()
        {
            if (Vector3.Dot(transform.up, Vector3.up) > 0.4f || _body.linearVelocity.sqrMagnitude > 1f)
            {
                _flippedTime = 0f;
                return;
            }
            _flippedTime += Time.fixedDeltaTime;
            if (_flippedTime < 2.5f) return;
            _flippedTime = 0f;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(transform.position + Vector3.up * 1.2f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            Debug.Log("[Kamyonet] Ters döndü, düzeltildi.");
        }

        // Kamera: fareyle aracın etrafında döner, bırakınca arkasına geçer; hız arttıkça görüş açısı genişler. Tekerler döner.
        private void LateUpdate()
        {
            if (!IsDriving || _camera == null) return;
            float dt = Time.deltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * (mouseSensitivity * AlmostOriginal.Menu.GameSettings.MouseScale);
                if (delta.sqrMagnitude > 0.0001f)
                {
                    _camYaw += delta.x;
                    _camPitch = Mathf.Clamp(_camPitch - delta.y, -5f, 60f);
                    _lastMouseTime = Time.time;
                }
            }
            if (Time.time - _lastMouseTime > recenterDelaySec && Mathf.Abs(_speed) > 1f)
            {
                float behind = transform.eulerAngles.y + (_speed < -0.5f ? 180f : 0f);
                _camYaw = Mathf.LerpAngle(_camYaw, behind, 3f * dt);
                _camPitch = Mathf.Lerp(_camPitch, 12f, 2f * dt);
            }

            Vector3 target = transform.position + Vector3.up * cameraHeightM;
            _rig.position = Vector3.SmoothDamp(_rig.position, target, ref _rigVelocity, 0.08f);
            _rig.rotation = Quaternion.Euler(_camPitch, _camYaw, 0f);

            // Duvar/bina arkasında kalmasın: kameradan araca ışın, çarparsa yaklaş.
            float distance = cameraDistanceM;
            Vector3 back = -_rig.forward;
            int hits = Physics.RaycastNonAlloc(_rig.position, back, _camHits, cameraDistanceM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (_camHits[i].collider.transform.IsChildOf(transform)) continue; // Kendi gövdesi.
                if (_camHits[i].collider.attachedRigidbody != null) continue; // Kasadaki ürünler kamerayı itmesin.
                distance = Mathf.Min(distance, Mathf.Max(1.5f, _camHits[i].distance - 0.3f));
            }
            _camera.localPosition = new Vector3(0f, 0f, -distance);

            if (_cam != null) _cam.fieldOfView = Mathf.Lerp(baseFov, fastFov, Mathf.Clamp01(Mathf.Abs(_speed) / maxSpeedMps));

            // Görsel tekerler fiziğe göre: süspansiyonla iner çıkar, döner, ön tekerler kırılır.
            for (int i = 0; i < _colliders.Count && i < _allWheels.Count; i++)
            {
                _colliders[i].GetWorldPose(out Vector3 pos, out Quaternion rot);
                _allWheels[i].SetPositionAndRotation(pos, rot * Quaternion.Euler(0f, 0f, 90f));
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(cargoCenter, cargoHalfExtents * 2f);
        }
    }
}
