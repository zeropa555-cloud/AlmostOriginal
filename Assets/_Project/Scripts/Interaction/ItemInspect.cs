// ============================================================================
// Almost Original: Fake & Flip Simulator · ItemInspect.cs
// Mekanik: İnceleme ekranı: eldeki eşya [Q] ile ekranın ortasına gelir, sürükleyerek çevrilir,
//          tekerlekle yakınlaşır.
// Neden:   Sahte/orijinal ayrımı detaylara bakmayı gerektiriyor; oyuncunun ürünü her açıdan
//          inceleyebilmesi için.
// ============================================================================

using AlmostOriginal.Player;
using AlmostOriginal.Repair;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Eldeki eşyayı inceleme ekranı: eşya elde [Q] → ekranın ortasına gelir, sürükleyerek çevrilir, tekerlekle yakınlaşır.
    /// [Q] / [E] / [Esc] ya da düğme ile eline geri döner. Her eşya için çalışır (telefon, tablet, kutu...).
    /// Eşya eldeki gibi ayrı kamerayla en önde çizilir; duvara girse de görünür.
    /// Sahnede kurulum gerekmez: ilk kullanımda kendini kurar. Sıcak yol: inceleme açıkken karede O(1).
    /// </summary>
    public sealed class ItemInspect : MonoBehaviour
    {
        private const float RotateDegPerPx = 0.35f;
        private const float MoveSeconds = 0.3f;

        private static ItemInspect _instance;

        private enum Phase { None, Enter, Look, Leave }

        private Phase _phase;
        private Pickup _item;
        private Interactor _interactor;
        private FirstPersonController _player;
        private Camera _cam;
        private Vector3 _centerLocal;
        private Quaternion _viewRot;
        private float _dist, _minDist, _maxDist;
        private float _anim;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private bool _dragging;
        private GameObject _ui;
        private Text _title, _hint;
        private IInspectAction _action;

        public static bool IsOpen => _instance != null && _instance._phase != Phase.None;

        public static ItemInspect Get()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("IncelemeEkrani");
            _instance = go.AddComponent<ItemInspect>();
            return _instance;
        }

        private void Awake()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            BuildUi();
            _ui.SetActive(false);
        }

        public void Begin(Pickup item, Interactor interactor)
        {
            if (_phase != Phase.None || item == null || interactor == null || interactor.ViewTransform == null) return;
            _item = item;
            _interactor = interactor;
            _cam = interactor.ViewTransform.GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;

            // Eşyanın merkezi ve boyu: uzaklık boyuna göre (küçük eşya yakın, büyük eşya uzak).
            Bounds b = new Bounds(item.transform.position, Vector3.zero); bool first = true;
            foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            _centerLocal = item.transform.InverseTransformPoint(b.center);
            float size = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
            _dist = Mathf.Clamp(size * 2.8f, 0.16f, 1.2f);
            _minDist = _dist * 0.45f;
            _maxDist = _dist * 2f;

            // Başlangıç: üst yüzü (telefonda ekran) kameraya, ürünün üst ucu ekranın yukarısına.
            Transform c = _cam.transform;
            _viewRot = Quaternion.LookRotation(-c.up, -c.forward); // Modelin üst ucu yerel -Z'de (Blender'dan gelen eksen).

            item.SuspendFollow = true;
            interactor.enabled = false;
            if (_player != null) _player.InputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _fromPos = item.transform.position; _fromRot = item.transform.rotation; _anim = 0f;
            _phase = Phase.Enter;
            _dragging = false;
            _title.text = item.DisplayName;
            _action = item.GetComponent<IInspectAction>();
            RefreshHint();
            _ui.SetActive(true);
        }

        private void Close()
        {
            if (_phase != Phase.Look) return;
            _fromPos = _item.transform.position; _fromRot = _item.transform.rotation; _anim = 0f;
            _phase = Phase.Leave;
        }

        private void Finish()
        {
            _phase = Phase.None;
            _ui.SetActive(false);
            if (_item != null) _item.SuspendFollow = false; // Eşya kendi LateUpdate'inde ele döner.
            if (_player != null) _player.InputLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_interactor != null)
            {
                _interactor.enabled = true;
                _interactor.ResumeHolding();
            }
            _item = null;
            _action = null;
        }

        private void RefreshHint()
        {
            string extra = _action != null ? "   ·   " + _action.InspectPrompt : "";
            _hint.text = "Sürükle: çevir   ·   Tekerlek: yakınlaştır" + extra + "\n<size=16><color=#b0bec5>[Q] / [E] eline al</color></size>";
        }

        private void Update()
        {
            if (_phase == Phase.None) return;
            if (_item == null || !_item.IsHeld) { Finish(); return; }

            if (_phase == Phase.Enter || _phase == Phase.Leave)
            {
                _anim = Mathf.Min(1f, _anim + Time.deltaTime / MoveSeconds);
                float s = Mathf.SmoothStep(0f, 1f, _anim);
                if (_phase == Phase.Enter)
                {
                    Pose(out Vector3 p, out Quaternion r);
                    _item.transform.SetPositionAndRotation(Vector3.Lerp(_fromPos, p, s), Quaternion.Slerp(_fromRot, r, s));
                    if (_anim >= 1f) _phase = Phase.Look;
                }
                else
                {
                    Transform hold = _interactor != null ? _interactor.HoldPoint : null;
                    Vector3 toPos = hold != null ? hold.position : _fromPos;
                    Quaternion toRot = hold != null ? hold.rotation : _fromRot;
                    _item.transform.SetPositionAndRotation(Vector3.Lerp(_fromPos, toPos, s), Quaternion.Slerp(_fromRot, toRot, s));
                    if (_anim >= 1f) Finish();
                }
                return;
            }

            Keyboard k = Keyboard.current;
            if (k != null && (k.qKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)) { Close(); return; }
            if (k != null && _action != null && k.fKey.wasPressedThisFrame) { _action.InspectAction(); RefreshHint(); }

            Mouse m = Mouse.current;
            if (m != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) _dist = Mathf.Clamp(_dist - Mathf.Sign(scroll) * _dist * 0.1f, _minDist, _maxDist);
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if ((m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame) && !overUi) _dragging = true;
                if (!m.leftButton.isPressed && !m.rightButton.isPressed) _dragging = false;
                if (_dragging)
                {
                    Vector2 d = m.delta.ReadValue();
                    Transform c = _cam.transform;
                    _viewRot = Quaternion.AngleAxis(-d.x * RotateDegPerPx, c.up) * Quaternion.AngleAxis(d.y * RotateDegPerPx, c.right) * _viewRot;
                }
            }
            Pose(out Vector3 pos, out Quaternion rot);
            _item.transform.SetPositionAndRotation(pos, rot);
        }

        // Eşyanın merkezi kameranın önünde sabit; dönüş merkez etrafında.
        private void Pose(out Vector3 pos, out Quaternion rot)
        {
            Transform c = _cam.transform;
            rot = _viewRot;
            pos = c.position + c.forward * _dist - rot * Vector3.Scale(_centerLocal, _item.transform.lossyScale);
        }

        private void BuildUi()
        {
            _ui = new GameObject("IncelemeArayuzu", typeof(RectTransform));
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
            ProtoUi.Anchor((RectTransform)bg.transform, 0.25f, 0f, 0.75f, 0f, 0f, 30f, 0f, 120f);
            _hint = ProtoUi.Label(bg.transform, 22, FontStyle.Normal, TextAnchor.MiddleCenter);
            _hint.color = new Color(1f, 0.88f, 0.55f);
            ProtoUi.Anchor(_hint.rectTransform, 0f, 0f, 0.74f, 1f, 16f, 6f, -8f, -6f);
            Button back = ProtoUi.Button(bg.transform, "Eline al (Q)", new Color(0.2f, 0.5f, 0.3f), Close);
            ProtoUi.Anchor((RectTransform)back.transform, 0.75f, 0.18f, 1f, 0.82f, 0f, 0f, -14f, 0f);
        }
    }
}
