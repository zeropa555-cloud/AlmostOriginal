// ============================================================================
// Almost Original: Fake & Flip Simulator · ShopDisplayZone.cs
// Mekanik: Dükkân vitrini: içinde duran ürün satışta sayılır, müşteri sadece buradakine bakar.
// Neden:   Depo ile satıştaki malı ayırmak için; konum kontrolüyle ucuz.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace AlmostOriginal.Shop
{
    /// <summary>
    /// Dükkân vitrini: içinde duran ürün dükkânda satışta sayılır, gelen müşteri sadece buradakine bakar.
    /// Depo raflarından ayrı: raftaki mal online ilanla, vitrindeki mal dükkânda satılır.
    /// Fizik tetikleyicisi kullanmaz; sadece konum kontrolü (O(ürün × vitrin)).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ShopDisplayZone : MonoBehaviour
    {
        private static readonly List<ShopDisplayZone> Zones = new List<ShopDisplayZone>(4);
        private const float BottomMarginM = 0.3f;
        private const float XzMarginM = 0.05f;
        private BoxCollider _box;

        public static IReadOnlyList<ShopDisplayZone> All => Zones;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Zones.Clear();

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
            Vector3 half = _box.size * 0.5f;
            // Alt sınırda pay: ürünün merkezi (pivot) masa yüzeyinde ya da biraz altında olabilir.
            return Mathf.Abs(local.x) <= half.x + XzMarginM && Mathf.Abs(local.z) <= half.z + XzMarginM &&
                   local.y >= -half.y - BottomMarginM && local.y <= half.y;
        }

        /// <summary>Nokta herhangi bir vitrinin içinde mi?</summary>
        public static bool IsOnDisplay(Vector3 worldPoint)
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
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
