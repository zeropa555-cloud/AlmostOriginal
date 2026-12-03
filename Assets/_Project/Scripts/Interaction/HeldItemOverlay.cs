// ============================================================================
// Almost Original: Fake & Flip Simulator · HeldItemOverlay.cs
// Mekanik: Eldeki eşyayı ayrı bir 'overlay' kamerayla her şeyin önünde çizer.
// Neden:   Eşya duvara ya da tezgâha girse bile görünür kalsın, ele çekme hesabı gerekmesin diye.
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// Eldeki eşyayı ayrı bir "overlay" kamerayla her şeyin önünde çizer (çoğu FPS oyununun yöntemi).
    /// Böylece eşya duvara/tezgâha girse bile içinde kaybolmaz, ele çekme hesabına gerek kalmaz, titreme olmaz.
    /// Gereken katman SceneBuilder tarafından eklenir.
    /// </summary>
    public static class HeldItemOverlay
    {
        public const string LayerName = "ElimdekiEsya";

        /// <summary>Katman yoksa -1: eşya normal çizilir (duvara girebilir).</summary>
        public static int LayerIndex => LayerMask.NameToLayer(LayerName);

        public static void Setup(Camera mainCamera)
        {
            int layer = LayerIndex;
            if (layer < 0)
            {
                Debug.LogWarning($"[HeldItemOverlay] '{LayerName}' katmanı yok. Unity'de 'Almost Original > Sahneyi Kur - Güncelle' butonuna bir kez bas.");
                return;
            }

            int mask = 1 << layer;
            mainCamera.cullingMask &= ~mask; // Ana kamera eldeki eşyayı çizmesin.

            var go = new GameObject("ElimdekiEsyaKamerasi");
            go.transform.SetParent(mainCamera.transform, false);
            var overlay = go.AddComponent<Camera>();
            overlay.cullingMask = mask;
            overlay.fieldOfView = mainCamera.fieldOfView;
            overlay.nearClipPlane = 0.01f;
            overlay.farClipPlane = 5f;

            UniversalAdditionalCameraData overlayData = overlay.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;

            UniversalAdditionalCameraData mainData = mainCamera.GetUniversalAdditionalCameraData();
            if (!mainData.cameraStack.Contains(overlay)) mainData.cameraStack.Add(overlay);
        }
    }
}
