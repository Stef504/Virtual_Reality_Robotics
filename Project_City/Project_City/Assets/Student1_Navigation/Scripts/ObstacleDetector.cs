using UnityEngine;

namespace CityNavigation
{
    // Fan of spherecasts in front of the car. Exposes the frontal distance and an avoidance steering value.
    public class ObstacleDetector : MonoBehaviour
    {
        public LayerMask obstacleMask = ~0;
        public float maxDistance = 15f;
        public int rayCount = 7;
        public float fanAngle = 70f;
        public float frontConeAngle = 12f;
        public float rayRadius = 0.4f;
        public Vector3 sensorOffset = new Vector3(0f, 0.6f, 2f);

        public float FrontDistance { get; private set; } = float.PositiveInfinity;
        // [-1, 1]: positive = steer right. Already weighted by how close the obstacles are.
        public float AvoidanceSteer { get; private set; }

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private float[] distances = new float[0];

        private void FixedUpdate() => Scan();

        private void Scan()
        {
            if (rayCount < 1) rayCount = 1;
            if (distances.Length != rayCount) distances = new float[rayCount];

            Vector3 origin = transform.TransformPoint(sensorOffset);
            float front = float.PositiveInfinity;
            float steer = 0f;

            for (int i = 0; i < rayCount; i++)
            {
                float t = rayCount == 1 ? 0.5f : i / (float)(rayCount - 1);
                float angle = Mathf.Lerp(-fanAngle * 0.5f, fanAngle * 0.5f, t);
                Vector3 dir = Quaternion.AngleAxis(angle, transform.up) * transform.forward;

                float dist = CastNearest(origin, dir);
                distances[i] = dist;

                if (Mathf.Abs(angle) <= frontConeAngle) front = Mathf.Min(front, dist);
                if (dist < maxDistance)
                    steer -= Mathf.Sin(angle * Mathf.Deg2Rad) * (1f - dist / maxDistance);
            }

            // Centered, symmetric obstacle: pick the right side.
            if (front < maxDistance && Mathf.Abs(steer) < 0.05f) steer = 0.3f;

            FrontDistance = front;
            AvoidanceSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        private float CastNearest(Vector3 origin, Vector3 dir)
        {
            int n = Physics.SphereCastNonAlloc(origin, rayRadius, dir, hits, maxDistance,
                obstacleMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int k = 0; k < n; k++)
            {
                if (hits[k].collider.transform.IsChildOf(transform)) continue;
                if (hits[k].distance < best) best = hits[k].distance;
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
        }
    }
}
