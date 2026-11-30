using UnityEngine;
using Nomonhan.Core;
namespace Nomonhan.Gameplay
{
    public static class CombatAim
    {
        // RaycastAll is deliberately filtered before selecting the nearest hit: ignoring
        // only the first self collider used to skip enemies later in the same segment.
        public static bool Cast(Vector3 origin, Vector3 direction, float distance, int sourceId, out RaycastHit nearest)
        {
            nearest = default(RaycastHit);
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance))
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                IPossessableEntity entity = Owner(hit.collider.transform);
                if (entity != null && entity.RuntimeUnitId == sourceId) continue;
                float d = (hit.point - origin).sqrMagnitude;
                if (d < best) { best = d; nearest = hit; }
            }
            return best < float.MaxValue;
        }

        private static bool IsChildOrSelf(Transform t, Transform root)
        {
            if (root == null) return false;
            for (Transform cur = t; cur != null; cur = cur.parent)
                if (cur == root) return true;
            return false;
        }

        public static bool IsInsideStaticWall(Vector3 worldPoint, float radius, out Collider wallCollider, Transform ignoreRoot = null)
        {
            wallCollider = null;
            Collider[] hits = Physics.OverlapSphere(worldPoint, radius);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null || c.isTrigger || c is TerrainCollider) continue;
                if (IsChildOrSelf(c.transform, ignoreRoot)) continue;
                if (Owner(c.transform) != null) continue;
                wallCollider = c;
                return true;
            }
            return false;
        }

        public static bool CastStaticWall(Vector3 origin, Vector3 direction, float distance, float radius, out RaycastHit nearest, Transform ignoreRoot = null)
        {
            nearest = default(RaycastHit);
            if (distance <= 1e-4f || direction.sqrMagnitude < 1e-6f) return false;
            float best = float.MaxValue;
            Vector3 dir = direction.normalized;
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, distance);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit h = hits[i];
                if (h.collider == null || h.collider.isTrigger || h.collider is TerrainCollider) continue;
                if (IsChildOrSelf(h.collider.transform, ignoreRoot)) continue;
                if (h.normal.y > 0.65f) continue; // Walkable slope/ramp floor, not a vertical wall
                if (Owner(h.collider.transform) != null) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    nearest = h;
                }
            }
            return best < float.MaxValue;
        }

        public static Vector3 SlideMoveAgainstWalls(Vector3 currentPos, Vector3 desiredDelta, float radius, float heightOffset, Transform ignoreRoot = null)
        {
            Vector3 flat = new Vector3(desiredDelta.x, 0f, desiredDelta.z);
            float dist = flat.magnitude;
            if (dist <= 1e-4f) return Vector3.zero;

            Vector3 origin = currentPos + Vector3.up * heightOffset;
            RaycastHit hit;
            if (CastStaticWall(origin, flat / dist, dist + 0.15f, radius, out hit, ignoreRoot))
            {
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude > 0.001f)
                {
                    n.Normalize();
                    Vector3 slid = Vector3.ProjectOnPlane(flat, n);
                    float slidDist = slid.magnitude;
                    if (slidDist > 1e-4f && !CastStaticWall(origin, slid / slidDist, slidDist + 0.12f, radius, out _, ignoreRoot))
                    {
                        return slid;
                    }
                }
                return Vector3.zero;
            }

            // Secondary overlap guard: prevent stepping into a wall if already flush against it
            Collider overlap;
            if (IsInsideStaticWall(origin + flat, radius * 0.85f, out overlap, ignoreRoot))
            {
                return Vector3.zero;
            }

            return flat;
        }
        public static IPossessableEntity Owner(Transform child)
        {
            for (Transform t = child; t != null; t = t.parent)
                foreach (MonoBehaviour component in t.GetComponents<MonoBehaviour>())
                    if (component is IPossessableEntity entity) return entity;
            return null;
        }
        public static bool CanSee(Vector3 origin, IPossessableEntity target, int sourceId)
        {
            if (target == null || target.EntityTransform == null) return false;
            SoldierController soldier = target as SoldierController;
            float height = soldier != null ? soldier.CurrentEyeHeight * 0.65f : 1.1f;
            Vector3 delta = target.EntityTransform.position + Vector3.up * height - origin;
            RaycastHit hit;
            return !Cast(origin, delta.normalized, delta.magnitude, sourceId, out hit)
                || Owner(hit.collider.transform) == target;
        }
        public static Vector3 Converge(Vector3 eye, Vector3 sight, Vector3 muzzle, int sourceId, float speed)
        {
            RaycastHit hit;
            Vector3 target = Cast(eye, sight, 1500f, sourceId, out hit) ? hit.point : eye + sight * 300f;
            Vector3 delta = target - muzzle;
            if (Vector3.Dot(delta, sight) < 0.1f) return sight;
            // Short/medium-range zeroing. Collision still starts at the physical muzzle.
            float flight = delta.magnitude / Mathf.Max(100f, speed);
            delta.y += 0.5f * 9.81f * flight * flight;
            return delta.normalized;
        }
    }
}
