using UnityEngine;

namespace CityNavigation
{
    // Fan of spherecasts plus a car-wide box cast in front of the car, and a short cast behind it.
    // Exposes the frontal distance, an avoidance steering value and the free space behind the car.
    public class ObstacleDetector : MonoBehaviour
    {
        public LayerMask obstacleMask = ~0;
        public float maxDistance = 15f;
        public int rayCount = 7;
        public float fanAngle = 70f;
        public float frontConeAngle = 12f;
        public float rayRadius = 0.4f;
        public Vector3 sensorOffset = new Vector3(0f, 0.6f, 2f);

        [Header("Frontal corridor")]
        [Tooltip("Half width (m) of the strip swept by the car: anything inside it counts as in front, whatever the ray spacing.")]
        public float frontHalfWidth = 2f;
        [Tooltip("Half height (m) of the strip around the sensor: lower obstacles (curbs) are ignored.")]
        public float frontHalfHeight = 0.3f;

        [Header("Rear")]
        public float rearDistanceToCheck = 6f;

        public float FrontDistance { get; private set; } = float.PositiveInfinity;
        // Collider that determines FrontDistance (null if nothing is in front). Useful to debug unexpected stops.
        public Collider FrontCollider { get; private set; }
        public float RearDistance { get; private set; } = float.PositiveInfinity;
        // [-1, 1]: positive = steer right. Already weighted by how close the obstacles are.
        public float AvoidanceSteer { get; private set; }

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[16];
        private float[] distances = new float[0];

        private void FixedUpdate() => Scan();

        private void Scan()
        {
            if (rayCount < 1) rayCount = 1;
            if (distances.Length != rayCount) distances = new float[rayCount];

            Vector3 origin = transform.TransformPoint(sensorOffset);
            float front = float.PositiveInfinity;
            Collider frontHit = null;
            float steer = 0f;

            for (int i = 0; i < rayCount; i++)
            {
                float t = rayCount == 1 ? 0.5f : i / (float)(rayCount - 1);
                float angle = Mathf.Lerp(-fanAngle * 0.5f, fanAngle * 0.5f, t);
                Vector3 dir = Quaternion.AngleAxis(angle, transform.up) * transform.forward;

                float dist = CastNearest(origin, dir, maxDistance, out Collider hit);
                distances[i] = dist;

                // Frontal if inside the narrow cone, or if the hit point lies within the corridor swept by the car.
                bool frontal = Mathf.Abs(angle) <= frontConeAngle
                    || (dist < maxDistance && Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad)) * dist <= frontHalfWidth);
                if (frontal && dist < front) { front = dist; frontHit = hit; }

                if (dist < maxDistance)
                    steer -= Mathf.Sin(angle * Mathf.Deg2Rad) * (1f - dist / maxDistance);
            }

            // Car-wide strip: catches what falls between two rays; obstacles already touching the sensor are distance 0.
            float strip = CastStrip(origin, out Collider stripHit);
            if (strip < front) { front = strip; frontHit = stripHit; }

            // Centered, symmetric obstacle: pick the right side.
            if (front < maxDistance && Mathf.Abs(steer) < 0.05f) steer = 0.3f;

            FrontDistance = front;
            FrontCollider = frontHit;
            AvoidanceSteer = Mathf.Clamp(steer, -1f, 1f);

            Vector3 rear = transform.TransformPoint(new Vector3(sensorOffset.x, sensorOffset.y, -sensorOffset.z));
            RearDistance = CastNearest(rear, -transform.forward, rearDistanceToCheck, out Collider _);
        }

        private float CastStrip(Vector3 origin, out Collider collider)
        {
            collider = null;
            Vector3 half = new Vector3(frontHalfWidth, frontHalfHeight, rayRadius);

            int touching = Physics.OverlapBoxNonAlloc(origin, half, overlaps, transform.rotation,
                obstacleMask, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < touching; k++)
            {
                if (overlaps[k].transform.IsChildOf(transform)) continue;
                collider = overlaps[k];
                return 0f;
            }

            int n = Physics.BoxCastNonAlloc(origin, half, transform.forward, hits, transform.rotation,
                maxDistance, obstacleMask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out collider);
        }

        private float CastNearest(Vector3 origin, Vector3 dir, float distance, out Collider collider)
        {
            int n = Physics.SphereCastNonAlloc(origin, rayRadius, dir, hits, distance,
                obstacleMask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out collider);
        }

        // The results of the NonAlloc casts are not sorted by distance: take the closest one that is not the car itself.
        private float Nearest(int count, out Collider collider)
        {
            float best = float.PositiveInfinity;
            collider = null;
            for (int k = 0; k < count; k++)
            {
                if (hits[k].collider.transform.IsChildOf(transform)) continue;
                if (hits[k].distance < best) { best = hits[k].distance; collider = hits[k].collider; }
            }
            return best;
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = transform.TransformPoint(sensorOffset);
            for (int i = 0; i < distances.Length; i++)
            {
                float t = distances.Length == 1 ? 0.5f : i / (float)(distances.Length - 1);
                float angle = Mathf.Lerp(-fanAngle * 0.5f, fanAngle * 0.5f, t);
                Vector3 dir = Quaternion.AngleAxis(angle, transform.up) * transform.forward;
                Gizmos.color = distances[i] < maxDistance ? Color.red : Color.green;
                Gizmos.DrawLine(origin, origin + dir * Mathf.Min(distances[i], maxDistance));
            }

            // Frontal corridor.
            Gizmos.color = Color.yellow;
            Gizmos.matrix = Matrix4x4.TRS(origin + transform.forward * Mathf.Min(FrontDistance, maxDistance) * 0.5f,
                transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(frontHalfWidth * 2f, frontHalfHeight * 2f,
                Mathf.Min(FrontDistance, maxDistance)));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
