// ============================================================================
// Almost Original: Fake & Flip Simulator · StorageZone.cs
// Mekanik: Depo sayılan alan (ör. rafın içi); içinde duran ürün 'depoda' sayılır.
// Neden:   Fizik tetikleyicisi olmadan, sadece konum kontrolüyle ucuz bir depo sistemi.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace AlmostOriginal.Inventory
{
    /// <summary>
    /// Depo sayılan alan (ör. bir rafın içi). İçinde duran ürün "depoda" sayılır.
    /// Fizik tetikleyicisi kullanmaz: sadece envanter açılınca konum kontrol edilir (O(ürün × alan)).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StorageZone : MonoBehaviour
    {
        [SerializeField] private string zoneName = "Raf";

        private static readonly List<StorageZone> Zones = new List<StorageZone>(8);

        private BoxCollider _box;

        public string ZoneName => zoneName;
        public static IReadOnlyList<StorageZone> All => Zones;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Zones.Clear(); // "Domain reload" kapalıysa eski oyundan kalanları temizle.

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true; // Oyuncuyu ve eşyaları itmesin.
        }

        private void OnEnable()
        {
            if (!Zones.Contains(this)) Zones.Add(this);
        }

        private void OnDisable() => Zones.Remove(this);

        /// <summary>Nokta bu alanın içinde mi (alan döndürülmüş olsa da doğru çalışır).</summary>
        public bool Contains(Vector3 worldPoint)
        {
            if (_box == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
            Vector3 half = _box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>Noktayı içeren ilk depo alanı; yoksa null.</summary>
        public static StorageZone Find(Vector3 worldPoint)
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i] != null && Zones[i].Contains(worldPoint)) return Zones[i];
            }
            return null;
        }

        private void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
