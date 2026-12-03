// ============================================================================
// Almost Original: Fake & Flip Simulator · RepairBenchZone.cs
// Mekanik: Tamir tezgâhının üstü: bozuk ürün bu alandayken tamir açılır.
// Neden:   Fizik tetikleyicisi olmadan konum kontrolüyle ucuz bir alan.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace AlmostOriginal.Repair
{
    /// <summary>
    /// Tamir tezgâhının üstü. Bozuk ürün bu alanın içinde dururken [F] Tamir et açılır.
    /// Fizik tetikleyicisi kullanmaz; sadece konum kontrolü (O(alan sayısı), ~1).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RepairBenchZone : MonoBehaviour
    {
        private static readonly List<RepairBenchZone> Zones = new List<RepairBenchZone>(2);

        [Tooltip("Alanın kenarlarına eklenen pay (m). Ürün tezgâha oturunca tabanı yüzeyin milimetre altına inebiliyor.")]
        [SerializeField] private float marginM = 0.08f;

        private BoxCollider _box;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Zones.Clear(); // "Domain reload" kapalıysa temizle.

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void OnEnable()
        {
            if (!Zones.Contains(this)) Zones.Add(this);
        }

        private void OnDisable() => Zones.Remove(this);

        public bool Contains(Vector3 worldPoint)
        {
            if (_box == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
            // Pay dünyadaki metre cinsinden; alanın ölçeğine göre yerel birime çevrilir.
            Vector3 scale = transform.lossyScale;
            Vector3 half = _box.size * 0.5f + new Vector3(
                marginM / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
                marginM / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
                marginM / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        public static bool IsOnBench(Vector3 worldPoint)
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i] != null && Zones[i].Contains(worldPoint)) return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
