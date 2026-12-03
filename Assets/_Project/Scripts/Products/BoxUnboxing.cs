// ============================================================================
// Almost Original: Fake & Flip Simulator · BoxUnboxing.cs
// Mekanik: Kutu açma ekranı: kutu fareyle çevrilir, mühürler sürüklenerek soyulur, kapak
//          sürüklenerek açılır, içindekiler alınır.
// Neden:   Kart paketi açar gibi tatmin edici bir an yaratmak; oyunun 'unboxing' hissini taşımak
//          için.
// ============================================================================

using AlmostOriginal.Interaction;
using AlmostOriginal.Player;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Products
{
    /// <summary>
    /// Kutu açma ekranı (kart paketi açar gibi): kutu ekranın önüne gelir, fareyle çevrilir, tekerlekle yakınlaşır.
    /// 1) Mühürler parlar: basılı tutup sürükledikçe bant uçtan kıvrılarak soyulur, sonunda kopup uçar.
    /// 2) Kapak parlar: yukarı sürükleyince açılır (aşağı sürükleyince kapanır — toplamak da aynı ekranda).
    /// 3) [E] / "Masaya koy": kutu aldığın yere geri iner. [Esc] da aynısını yapar.
    /// Kendi Canvas'ını kodla kurar; sahnede kurulum gerekmez. Kare başına iş O(mühür sayısı), 2.
    /// </summary>
    public sealed class BoxUnboxing : MonoBehaviour
    {
        private const float TearDragPx = 140f;   // Soyulma kurulamazsa: bir mührü yırtmak için sürükleme.
        private const float PeelDragPx = 520f;   // Bandı baştan sona soymak için sürükleme (yavaş yavaş).
        private const float LidDragPx = 200f;    // Kapağı tam açmak için yukarı sürükleme.
        private const float RotateDegPerPx = 0.35f;
        private const float MoveSeconds = 0.35f;
        private const float StartDist = 0.34f; // Telefon kutusu boyu için; gerçek uzaklık kutunun boyuna göre hesaplanır.

        private static BoxUnboxing _instance;

        private enum Phase { None, Enter, Seals, Lid, Leave }
        private enum Drag { None, Rotate, Seal, Lid }

        private Phase _phase;
        private Drag _drag;
        private ProductBox _box;
        private Rigidbody _body;
        private bool _savedKinematic;
        private RigidbodyInterpolation _savedInterp;
        private Vector3 _restPos;
        private Quaternion _restRot;
        private Quaternion _viewRot;        // Kutunun ekrandaki dönüşü (dünya).
        private float _dist = StartDist, _minDist = 0.18f, _maxDist = 0.6f;
        private float _anim;                // Giriş/çıkış animasyonu 0-1.
        private Vector3 _animFromPos;
        private Quaternion _animFromRot;
        private Renderer _dragSeal;
        private SealPeel _peel;
        private GameObject _giveOnFinish; // Kutudan çıkan ürün: ekran kapanınca eline verilir.
        private readonly System.Collections.Generic.List<(GameObject go, int layer)> _savedLayers = new System.Collections.Generic.List<(GameObject, int)>(32);
        private float _peelStart;
        private float _dragAmount;
        private float _lidStartT;

        private FirstPersonController _player;
        private Interactor _interactor;
        private Camera _cam;
        private MaterialPropertyBlock _mpb;
        private GameObject _ui;
        private Text _title, _hint;

        public bool IsOpen => _phase != Phase.None;

        public static BoxUnboxing Get()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("KutuAcmaEkrani");
            _instance = go.AddComponent<BoxUnboxing>();
            return _instance;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _player = FindAnyObjectByType<FirstPersonController>();
            _interactor = FindAnyObjectByType<Interactor>();
            BuildUi();
            _ui.SetActive(false);
        }

        // ---------------- Giriş / çıkış ----------------

        public void Begin(ProductBox box)
        {
            if (IsOpen || box == null || _interactor == null || _interactor.ViewTransform == null) return;
            _cam = _interactor.ViewTransform.GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
            _box = box;
            _body = box.Pickup.Body;
            _restPos = box.transform.position;
            _restRot = box.transform.rotation;
            _savedKinematic = _body.isKinematic;
            _savedInterp = _body.interpolation;
            _body.isKinematic = true;
            _body.interpolation = RigidbodyInterpolation.None;

            if (_player != null) _player.InputLocked = true;
            _interactor.ClearPrompt();
            _interactor.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Ekrandaki başlangıç dönüşü: ön yüz kameraya, görselin yukarısı ekranın yukarısına.
            Transform c = _cam.transform;
            Quaternion face = Quaternion.LookRotation(-c.forward, c.up) *
                              Quaternion.Inverse(Quaternion.LookRotation(box.FrontLocal, box.ImageUpLocal));
            _viewRot = face; // Düz: ön yüz tam kameraya, görselin yukarısı ekranın yukarısına.
            // Uzaklık kutunun boyuna göre: büyük kutu (tablet) ekranı kaplayıp kameraya girmesin.
            Bounds bb = new Bounds(box.transform.position, Vector3.zero); bool firstB = true;
            foreach (Renderer r in box.GetComponentsInChildren<Renderer>())
            {
                if (firstB) { bb = r.bounds; firstB = false; } else bb.Encapsulate(r.bounds);
            }
            float ext = Mathf.Max(bb.extents.x, Mathf.Max(bb.extents.y, bb.extents.z));
            _dist = Mathf.Clamp(ext * 3.4f, StartDist, 1.4f);
            _minDist = _dist * 0.5f;
            _maxDist = _dist * 1.8f;
            _animFromPos = _restPos; _animFromRot = _restRot; _anim = 0f;
            SetOverlayLayer(true); // Kutu duvara/tezgâha girmesin: eldeki eşya gibi en önde çizilir.
            _phase = Phase.Enter;
            _drag = Drag.None;
            _ui.SetActive(true);
            RefreshText();
        }

        private void PutBack()
        {
            if (_phase == Phase.None || _phase == Phase.Leave || _box.Animating) return;
            ClearGlow();
            _animFromPos = _box.transform.position; _animFromRot = _box.transform.rotation; _anim = 0f;
            _phase = Phase.Leave;
            _drag = Drag.None;
            RefreshText();
        }

        private void SetOverlayLayer(bool on)
        {
            int layer = HeldItemOverlay.LayerIndex;
            if (on)
            {
                _savedLayers.Clear();
                if (layer < 0) return;
                foreach (Renderer r in _box.GetComponentsInChildren<Renderer>(true))
                {
                    _savedLayers.Add((r.gameObject, r.gameObject.layer));
                    r.gameObject.layer = layer;
                }
            }
            else
            {
                foreach (var (go, l) in _savedLayers) if (go != null) go.layer = l;
                _savedLayers.Clear();
            }
        }

        private void Finish()
        {
            SetOverlayLayer(false);
            _box.transform.SetPositionAndRotation(_restPos, _restRot);
            _body.isKinematic = _savedKinematic;
            _body.interpolation = _savedInterp;
            _body.WakeUp();
            if (_player != null) _player.InputLocked = false;
            _interactor.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _ui.SetActive(false);
            _phase = Phase.None;
            _box = null;
            if (_giveOnFinish != null)
            {
                GameObject item = _giveOnFinish;
                _giveOnFinish = null;
                item.SetActive(true);
                if (item.TryGetComponent(out Pickup p) && _interactor.Held == null) p.Interact(_interactor);
            }
        }

        // ---------------- Kare döngüsü ----------------

        private void Update()
        {
            if (_phase == Phase.None) return;
            if (_box == null) { _phase = Phase.None; _ui.SetActive(false); return; }

            if (_phase == Phase.Enter || _phase == Phase.Leave)
            {
                _anim = Mathf.Min(1f, _anim + Time.deltaTime / MoveSeconds);
                float s = Mathf.SmoothStep(0f, 1f, _anim);
                if (_phase == Phase.Enter)
                {
                    PoseAt(_viewRot, _dist, out Vector3 p, out Quaternion r);
                    _box.transform.SetPositionAndRotation(Vector3.Lerp(_animFromPos, p, s), Quaternion.Slerp(_animFromRot, r, s));
                    if (_anim >= 1f) { _phase = _box.IsSealed ? Phase.Seals : Phase.Lid; RefreshText(); }
                }
                else
                {
                    _box.transform.SetPositionAndRotation(Vector3.Lerp(_animFromPos, _restPos, s), Quaternion.Slerp(_animFromRot, _restRot, s));
                    if (_anim >= 1f) Finish();
                }
                return;
            }

            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) { PutBack(); return; }
            if (mouse != null) HandleMouse(mouse);

            PoseAt(_viewRot, _dist, out Vector3 pos, out Quaternion rot);
            _box.transform.SetPositionAndRotation(pos, rot);
            UpdateGlow();
        }

        // Kutunun merkezi kameranın önünde sabit bir noktada kalır; dönüş merkez etrafında.
        private void PoseAt(Quaternion rot, float dist, out Vector3 pos, out Quaternion outRot)
        {
            Transform c = _cam.transform;
            Vector3 center = c.position + c.forward * dist;
            Vector3 scaledCenter = Vector3.Scale(_box.CenterLocal, _box.transform.lossyScale);
            pos = center - rot * scaledCenter;
            outRot = rot;
        }

        private void HandleMouse(Mouse mouse)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) _dist = Mathf.Clamp(_dist - Mathf.Sign(scroll) * _dist * 0.09f, _minDist, _maxDist);

            Vector2 delta = mouse.delta.ReadValue();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.leftButton.wasPressedThisFrame && !overUi) StartDrag(mouse.position.ReadValue());
            if (mouse.rightButton.wasPressedThisFrame && !overUi) _drag = Drag.Rotate;

            if (_drag == Drag.Rotate && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            {
                Transform c = _cam.transform;
                _viewRot = Quaternion.AngleAxis(-delta.x * RotateDegPerPx, c.up) *
                           Quaternion.AngleAxis(delta.y * RotateDegPerPx, c.right) * _viewRot;
            }
            else if (_drag == Drag.Seal && mouse.leftButton.isPressed)
            {
                _dragAmount += delta.magnitude;
                if (_peel != null)
                {
                    // Uzun bant (ör. tablet kutusu) daha çok sürükleme ister: hız bant boyuna göre (5 cm = 1x, en fazla 4x).
                    float scale = Mathf.Clamp(_peel.Length / 0.05f, 1f, 4f);
                    _peel.SetProgress(_peelStart + _dragAmount / (PeelDragPx * scale));
                    if (_peel.Progress >= 1f) TearCurrent();
                }
                else if (_dragAmount >= TearDragPx) TearCurrent();
            }
            else if (_drag == Drag.Lid && mouse.leftButton.isPressed)
            {
                _dragAmount += delta.y; // Yukarı sürükleme pozitif.
                _box.LidT = _lidStartT + _dragAmount / LidDragPx;
            }

            if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed && _drag != Drag.None) EndDrag();
        }

        private void StartDrag(Vector2 screen)
        {
            Ray ray = _cam.ScreenPointToRay(screen);
            _dragAmount = 0f;
            if (_phase == Phase.Seals)
            {
                Renderer hit = SealUnder(ray);
                if (hit != null)
                {
                    _drag = Drag.Seal; _dragSeal = hit;
                    hit.bounds.IntersectRay(ray, out float hd);
                    _peel = SealPeel.For(hit, _box.transform.TransformDirection(_box.FrontLocal), _box.transform.TransformPoint(_box.CenterLocal), ray.GetPoint(hd));
                    if (_peel != null && !_peel.Ready) _peel = null;
                    _peelStart = _peel != null ? _peel.Progress : 0f;
                    return;
                }
            }
            else if (_phase == Phase.Lid && _box.IsOpen && !_box.Animating && _box.HasAnyContent && ContentUnder(ray))
            {
                TakeOut(ray); return;
            }
            else if (_phase == Phase.Lid && _box.IsOpen && !_box.Animating && _box.Accepts(_interactor.Held) && TrayUnder(ray))
            {
                PutIn(); return;
            }
            else if (_phase == Phase.Lid && LidUnder(ray))
            {
                _drag = Drag.Lid; _lidStartT = _box.LidT; return;
            }
            _drag = Drag.Rotate;
        }

        private void EndDrag()
        {
            if (_drag == Drag.Lid) _box.AnimateLid(_box.LidT > (_lidStartT > 0.5f ? 0.7f : 0.3f));
            _drag = Drag.None;
            _dragSeal = null;
            _peel = null;
            RefreshText();
        }

        private bool ContentUnder(Ray ray)
        {
            foreach (Renderer r in _box.ContentRenderers)
                if (r != null && r.gameObject.activeInHierarchy && r.bounds.IntersectRay(ray)) return true;
            return false;
        }

        // Boş kutunun içi: kapak hariç kutunun kendi parçaları.
        private bool TrayUnder(Ray ray)
        {
            foreach (Renderer r in _box.GetComponentsInChildren<Renderer>())
                if (!_box.IsLidRenderer(r) && r.bounds.IntersectRay(ray)) return true;
            return false;
        }

        private bool LidUnder(Ray ray)
        {
            foreach (Renderer r in _box.LidRenderers)
                if (r.bounds.IntersectRay(ray)) return true;
            return false;
        }

        // Ürünü kutudan çıkar: kutu masaya döner, ürün eline gelir.
        private void TakeOut(Ray ray)
        {
            _drag = Drag.None;
            ClearGlow();
            _giveOnFinish = _box.TakeUnder(ray, _restPos + Vector3.up * 0.08f, _restRot);
            if (_giveOnFinish == null) return;
            // Kutudaki modelden kopyalanan eşya "en önde çiz" katmanını almasın.
            int overlay = HeldItemOverlay.LayerIndex;
            foreach (Transform tr in _giveOnFinish.GetComponentsInChildren<Transform>(true))
                if (overlay >= 0 && tr.gameObject.layer == overlay) tr.gameObject.layer = 0;
            PutBack();
        }

        // Elindeki ürünü boş kutuya geri koy.
        private void PutIn()
        {
            _drag = Drag.None;
            Pickup held = _interactor.Held;
            if (held == null) return;
            held.Drop();
            _box.PutBack(held);
            RefreshText();
        }

        private Renderer SealUnder(Ray ray)
        {
            Renderer best = null; float bestDist = float.MaxValue;
            foreach (Renderer s in _box.Seals)
            {
                if (s == null || !s.gameObject.activeSelf) continue;
                if (s.bounds.IntersectRay(ray, out float d) && d < bestDist) { best = s; bestDist = d; }
            }
            return best;
        }

        private void TearCurrent()
        {
            Renderer seal = _dragSeal;
            SealPeel peel = _peel;
            _drag = Drag.None; _dragSeal = null; _peel = null;
            if (seal == null) return;
            seal.SetPropertyBlock(null);
            // Tamamen kalkan bant kutudan kopup uçar, sonra kaybolur.
            SealFlyAway.Launch(seal, peel != null ? peel.OutwardWorld() : -_cam.transform.forward, _cam.transform.up);
            _box.TearSeal(seal);
            if (!_box.IsSealed) _phase = Phase.Lid;
            RefreshText();
        }

        // ---------------- Parıltı ----------------

        // Yapılacak yer parlar: mühür aşamasında mühürler, kapak aşamasında kapak. Sürüklenen mühür kızarır.
        private void UpdateGlow()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            Color glow = Color.Lerp(Color.white, new Color(1.7f, 1.45f, 0.75f), pulse);
            foreach (Renderer s in _box.Seals)
            {
                if (s == null || !s.gameObject.activeSelf) continue;
                Color c = _phase != Phase.Seals ? Color.white
                        : s == _dragSeal ? new Color(1.12f, 1.05f, 0.95f)
                        : glow;
                SetTint(s, c);
            }
            bool canTake = _phase == Phase.Lid && _box.IsOpen && !_box.Animating && _box.HasAnyContent;
            foreach (Renderer r in _box.ContentRenderers)
                if (r != null) SetTint(r, canTake ? Color.Lerp(Color.white, glow, 0.5f) : Color.white);
            // Kapak: kapalıyken açmak için parlar; içinde ürün varken (açık) ürün parlasın, kapak değil.
            bool lidGlow = _phase == Phase.Lid && _drag != Drag.Lid && !_box.Animating && !canTake && !(_box.IsOpen && _box.Accepts(_interactor.Held));
            foreach (Renderer lid in _box.LidRenderers)
                SetTint(lid, lidGlow ? Color.Lerp(Color.white, glow, 0.6f) : Color.white);
        }

        private void SetTint(Renderer r, Color c)
        {
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_mpb);
        }

        private void ClearGlow()
        {
            foreach (Renderer s in _box.Seals) if (s != null) s.SetPropertyBlock(null);
            foreach (Renderer r in _box.ContentRenderers) if (r != null) r.SetPropertyBlock(null);
            foreach (Renderer lid in _box.LidRenderers) lid.SetPropertyBlock(null);
        }

        // ---------------- Arayüz ----------------

        private void RefreshText()
        {
            if (_box == null) return;
            _title.text = _box.ProductName + " kutusu  ·  " + (_box.IsSealed ? "mühürlü" : "açılmış");
            string step = _phase == Phase.Seals ? "Parlayan mühür bandını tut, yavaş yavaş sürükle: soyulur."
                        : _phase == Phase.Lid ? (!_box.IsOpen ? "Parlayan kapağı yukarı sürükle: aç."
                            : _box.Accepts(_interactor.Held) ? "Kutuya tıkla: elindekini geri koy.\nKapağı aşağı sürükle: kapat."
                            : _box.HasAnyContent ? "Parlayan eşyaya tıkla: kutudan çıkar (eline gelir).\nKapağı aşağı sürükle: kapat."
                            : "Kapağı aşağı sürükle: kapat (toplamak için).")
                        : "";
            _hint.text = step + "\n<size=16><color=#b0bec5>Sürükle: çevir   ·   Tekerlek: yakınlaştır   ·   [E] Masaya koy</color></size>";
        }

        private void BuildUi()
        {
            _ui = new GameObject("KutuAcmaArayuzu", typeof(RectTransform));
            _ui.transform.SetParent(transform, false);
            var canvas = _ui.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = _ui.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            _ui.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            _title = ProtoUi.Label(_ui.transform, 30, FontStyle.Bold, TextAnchor.UpperCenter);
            ProtoUi.Anchor(_title.rectTransform, 0f, 1f, 1f, 1f, 0f, -150f, 0f, -110f);
            var bg = ProtoUi.Panel(_ui.transform, "AltBant", new Color(0.05f, 0.06f, 0.08f, 0.75f));
            ProtoUi.Anchor((RectTransform)bg.transform, 0.2f, 0f, 0.8f, 0f, 0f, 30f, 0f, 130f);
            _hint = ProtoUi.Label(bg.transform, 22, FontStyle.Normal, TextAnchor.MiddleCenter);
            _hint.color = new Color(1f, 0.88f, 0.55f);
            ProtoUi.Anchor(_hint.rectTransform, 0f, 0f, 0.78f, 1f, 16f, 6f, -8f, -6f);
            Button put = ProtoUi.Button(bg.transform, "Masaya koy (E)", new Color(0.2f, 0.5f, 0.3f), PutBack);
            ProtoUi.Anchor((RectTransform)put.transform, 0.79f, 0.18f, 1f, 0.82f, 0f, 0f, -14f, 0f);
        }
    }
}
