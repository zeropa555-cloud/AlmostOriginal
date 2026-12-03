// ============================================================================
// Almost Original: Fake & Flip Simulator · PlacementController.cs
// Mekanik: Yerleştirme: baktığın düz yüzeyde yarı saydam 'hayalet' gösterir; E ile dik ve düzgün
//          yerleştirir, R ile döndürür.
// Neden:   Vitrin ve rafları düzenli dizebilmek; eşyayı fırlatmak yerine kontrollü koymak için.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Elde eşya varken baktığın düz yüzeyde (tezgâh, raf, zemin) yarı saydam bir "hayalet" gösterir.
    /// E: hayaletin olduğu yere dik ve düzgün yerleştirir. R / fare tekerleği: döndürür.
    /// Uygun yer yoksa hayalet gizlenir ve E eşyayı normal bırakır.
    /// Sıcak yol: karede 1 RaycastNonAlloc + 1 OverlapBoxNonAlloc, N ≤ 16; tahsis yok.
    /// Hayalet sadece eşya alınırken bir kez oluşturulur.
    /// </summary>
    public sealed class PlacementController : MonoBehaviour
    {
        [SerializeField] private Material ghostMaterial;
        [SerializeField] private Color ghostColor = new Color(0.55f, 0.9f, 1f, 0.35f);
        [SerializeField] private float placeReachM = 3f;
        [Tooltip("Yüzey normalinin yukarı bileşeni en az bu kadar olmalı (0.7 ≈ 45° eğim).")]
        [SerializeField] private float minUpNormal = 0.7f;
        [SerializeField] private float rotateStepDeg = 45f;
        [SerializeField] private float scrollStepDeg = 15f;

        private const int BufferSize = 16;
        private const float SurfaceGapM = 0.002f;
        private const float OverlapShrink = 0.9f;

        private readonly RaycastHit[] _hits = new RaycastHit[BufferSize];
        private readonly Collider[] _overlaps = new Collider[BufferSize];

        private Pickup _item;
        private Collider _player;
        private Transform _ghost;
        private float _yawDeg;
        private Vector3 _targetPos;
        private Quaternion _targetRot;

        public void Begin(Pickup item, Collider player)
        {
            End();
            _item = item;
            _player = player;
            _yawDeg = item.transform.eulerAngles.y;
            if (ghostMaterial == null) ghostMaterial = CreateGhostMaterial(ghostColor);
            _ghost = BuildGhost(item);
            _ghost.gameObject.SetActive(false);
        }

        public void End()
        {
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
            _item = null;
        }

        /// <summary>Her karede çağrılır. Yerleştirilebilir bir yer varsa true.</summary>
        public bool UpdatePreview(Camera cam, Keyboard keyboard, Mouse mouse)
        {
            if (_item == null || _ghost == null) return false;

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) _yawDeg += rotateStepDeg;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.01f) _yawDeg += scrollStepDeg;
                else if (scroll < -0.01f) _yawDeg -= scrollStepDeg;
            }

            if (!TryFindSurface(cam.transform, out RaycastHit hit) || hit.normal.y < minUpNormal)
            {
                return HideGhost();
            }

            Quaternion rot = Quaternion.Euler(0f, _yawDeg, 0f);
            Vector3 offset = _item.UprightCenterOffset;
            Vector3 extents = _item.UprightExtents;
            Vector3 pos = hit.point
                          + Vector3.up * (extents.y - offset.y + SurfaceGapM)
                          - rot * new Vector3(offset.x, 0f, offset.z);

            if (IsBlocked(pos + rot * offset + Vector3.up * 0.01f, extents * OverlapShrink, rot))
            {
                return HideGhost();
            }

            _targetPos = pos;
            _targetRot = rot;
            _ghost.SetPositionAndRotation(pos, rot);
            if (!_ghost.gameObject.activeSelf) _ghost.gameObject.SetActive(true);
            return true;
        }

        public void Place()
        {
            if (_item == null) return;
            Pickup item = _item;
            Vector3 pos = _targetPos;
            Quaternion rot = _targetRot;
            item.PlaceAt(pos, rot); // Bu çağrı Interactor üzerinden End()'i tetikler.
        }

        private bool HideGhost()
        {
            if (_ghost.gameObject.activeSelf) _ghost.gameObject.SetActive(false);
            return false;
        }

        // En yakın, eldeki eşya ya da oyuncu olmayan isabet. O(N), N ≤ 16.
        private bool TryFindSurface(Transform cam, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(cam.position, cam.forward, _hits, placeReachM,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (IsIgnored(_hits[i].collider) || _hits[i].distance >= bestDistance) continue;
                bestDistance = _hits[i].distance;
                best = _hits[i];
                found = true;
            }
            return found;
        }

        private bool IsBlocked(Vector3 center, Vector3 halfExtents, Quaternion rot)
        {
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, _overlaps, rot,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsIgnored(_overlaps[i])) return true;
            }
            return false;
        }

        private bool IsIgnored(Collider col)
        {
            if (col == null || col == _player) return true;
            Rigidbody body = col.attachedRigidbody;
            return body != null && body == _item.Body;
        }

        private Transform BuildGhost(Pickup item)
        {
            Transform source = item.transform;
            var root = new GameObject("Hayalet").transform;
            root.localScale = source.lossyScale;
            Vector3 rootScale = source.lossyScale;

            MeshFilter[] filters = item.GetComponentsInChildren<MeshFilter>();
            for (int i = 0; i < filters.Length; i++)
            {
                Transform part = filters[i].transform;
                var go = new GameObject("Parca");
                go.transform.SetParent(root, false);
                go.transform.localPosition = source.InverseTransformPoint(part.position);
                go.transform.localRotation = Quaternion.Inverse(source.rotation) * part.rotation;
                Vector3 s = part.lossyScale;
                go.transform.localScale = new Vector3(
                    s.x / Mathf.Max(rootScale.x, 0.0001f),
                    s.y / Mathf.Max(rootScale.y, 0.0001f),
                    s.z / Mathf.Max(rootScale.z, 0.0001f));

                go.AddComponent<MeshFilter>().sharedMesh = filters[i].sharedMesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ghostMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return root;
        }

        private static Material CreateGhostMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                Debug.LogError("[PlacementController] URP Unlit shader yok; hayalet görünmeyebilir.");
                shader = Shader.Find("Sprites/Default");
            }
            var mat = new Material(shader) { name = "MAT_Hayalet (runtime)" };
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }

        private void OnDisable() => End();
    }
}
