
using System.Collections.Generic;
using UnityEngine;

namespace TeleopStudentModules
{
    public class PedestrianDetector : MonoBehaviour
    {
        public Transform pilotCar;

        [Header("Pedestrian Detection")]
        public float detectionRange = 10f;
        public float sensorHeight = 0.8f;

        [Range(0.5f, 10f)]
        public float rayStepDegrees = 2f;

        [Range(20f, 180f)]
        public float detectionHalfAngle = 90f;

        [Range(5f, 60f)]
        public float frontHalfAngle = 20f;

        [Header("Driving Corridor")]
        public float corridorLength = 10f;
        public float corridorHalfWidth = 1.5f;
        public float pedestrianRadiusMargin = 0.3f;
        public bool showCorridor = true;

        public enum PedestrianZone
        {
            LEFT,
            FRONT,
            RIGHT
        }

        [System.Serializable]
        public class PedestrianInfo
        {
            public string name;
            public float distance;
            public Vector3 worldPosition;
            public PedestrianZone zone;
            public bool inDrivingCorridor;
        }

        [Header("Detection Results")]
        public bool pedestrianDetected;
        public int pedestrianCount;

        public int frontPedestrianCount;
        public int leftPedestrianCount;
        public int rightPedestrianCount;
        public int corridorPedestrianCount;

        // Nearest pedestrian inside the corridor
        public float nearestPedestrianDistance = Mathf.Infinity;
        public string nearestPedestrianName = "None";

        public List<PedestrianInfo> detectedPedestrians =
            new List<PedestrianInfo>();

        public enum SafetyStatus
        {
            CLEAR,
            WARNING,
            STOP
        }

        [Header("Safety Settings")]
        public float warningDistance = 5f;
        public float stopDistance = 2f;

        [Header("Safety Results")]
        public SafetyStatus currentSafetyStatus = SafetyStatus.CLEAR;

        Transform FindPedestrian(Transform target)
        {
            PedestrianIdentity identity =
                target.GetComponentInParent<PedestrianIdentity>();

            if (identity != null)
                return identity.transform;

            return null;
        }

        PedestrianZone GetZone(Vector3 position)
        {
            Vector3 direction = position - pilotCar.position;
            direction.y = 0f;

            Vector3 forward = pilotCar.forward;
            forward.y = 0f;
            forward.Normalize();

            float angle = Vector3.SignedAngle(
                forward, direction, Vector3.up
            );

            if (angle < -frontHalfAngle)
                return PedestrianZone.LEFT;

            if (angle > frontHalfAngle)
                return PedestrianZone.RIGHT;

            return PedestrianZone.FRONT;
        }

        bool IsInDrivingCorridor(Vector3 position)
        {
            Vector3 relativePosition = position - pilotCar.position;
            relativePosition.y = 0f;

            Vector3 forward = pilotCar.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 right = pilotCar.right;
            right.y = 0f;
            right.Normalize();

            float forwardDistance =
                Vector3.Dot(relativePosition, forward);

            float lateralDistance =
                Mathf.Abs(Vector3.Dot(relativePosition, right));

            float effectiveHalfWidth =
                corridorHalfWidth + pedestrianRadiusMargin;

            return forwardDistance >= 0f &&
                   forwardDistance <= corridorLength &&
                   lateralDistance <= effectiveHalfWidth;
        }

        void Update()
        {
            detectedPedestrians.Clear();

            pedestrianDetected = false;
            pedestrianCount = 0;
            frontPedestrianCount = 0;
            leftPedestrianCount = 0;
            rightPedestrianCount = 0;
            corridorPedestrianCount = 0;

            nearestPedestrianDistance = Mathf.Infinity;
            nearestPedestrianName = "None";

            if (pilotCar == null)
            {
                UpdateSafetyStatus();
                return;
            }

            Dictionary<Transform, float> pedestrians =
                new Dictionary<Transform, float>();

            Vector3 origin =
                pilotCar.position + Vector3.up * sensorHeight;

            int rayCount = Mathf.Max(
                1,
                Mathf.CeilToInt(
                    2f * detectionHalfAngle / rayStepDegrees
                )
            );

            // Detect pedestrians over 180 degrees
            for (int i = 0; i <= rayCount; i++)
            {
                float angle = -detectionHalfAngle +
                    i * (2f * detectionHalfAngle / rayCount);

                Vector3 direction =
                    Quaternion.AngleAxis(angle, Vector3.up)
                    * pilotCar.forward;

                Debug.DrawRay(
                    origin,
                    direction * detectionRange,
                    Color.green
                );

                RaycastHit[] hits = Physics.RaycastAll(
                    origin,
                    direction,
                    detectionRange
                );

                foreach (RaycastHit hit in hits)
                {
                    if (hit.collider.transform.IsChildOf(pilotCar))
                        continue;

                    Transform pedestrian =
                        FindPedestrian(hit.collider.transform);

                    if (pedestrian == null)
                        continue;

                    if (!pedestrians.ContainsKey(pedestrian) ||
                        hit.distance < pedestrians[pedestrian])
                    {
                        pedestrians[pedestrian] = hit.distance;
                    }
                }
            }

            foreach (var entry in pedestrians)
            {
                PedestrianZone zone =
                    GetZone(entry.Key.position);

                bool inCorridor =
                    IsInDrivingCorridor(entry.Key.position);

                PedestrianInfo info = new PedestrianInfo
                {
                    name = entry.Key.name,
                    distance = entry.Value,
                    worldPosition = entry.Key.position,
                    zone = zone,
                    inDrivingCorridor = inCorridor
                };

                detectedPedestrians.Add(info);

                switch (zone)
                {
                    case PedestrianZone.LEFT:
                        leftPedestrianCount++;
                        break;

                    case PedestrianZone.FRONT:
                        frontPedestrianCount++;
                        break;

                    case PedestrianZone.RIGHT:
                        rightPedestrianCount++;
                        break;
                }

                // Only corridor pedestrians affect safety
                if (inCorridor)
                {
                    corridorPedestrianCount++;

                    if (entry.Value < nearestPedestrianDistance)
                    {
                        nearestPedestrianDistance = entry.Value;
                        nearestPedestrianName = entry.Key.name;
                    }
                }
            }

            detectedPedestrians.Sort(
                (a, b) => a.distance.CompareTo(b.distance)
            );

            pedestrianCount = detectedPedestrians.Count;
            pedestrianDetected = pedestrianCount > 0;

            UpdateSafetyStatus();
        }

        void UpdateSafetyStatus()
        {
            SafetyStatus newStatus = SafetyStatus.CLEAR;

            if (corridorPedestrianCount > 0)
            {
                if (nearestPedestrianDistance <= stopDistance)
                    newStatus = SafetyStatus.STOP;
                else if (nearestPedestrianDistance <= warningDistance)
                    newStatus = SafetyStatus.WARNING;
            }

            if (newStatus != currentSafetyStatus)
            {
                Debug.Log(
                    "[PedAware] " + currentSafetyStatus +
                    " -> " + newStatus +
                    " | Corridor: " + corridorPedestrianCount
                );
            }

            currentSafetyStatus = newStatus;
        }

        // Draw the corridor in the Scene view
        void OnDrawGizmosSelected()
        {
            if (!showCorridor || pilotCar == null)
                return;

            Vector3 forward = pilotCar.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 right = pilotCar.right;
            right.y = 0f;
            right.Normalize();

            float halfWidth =
                corridorHalfWidth + pedestrianRadiusMargin;

            Vector3 start = pilotCar.position + Vector3.up * 0.1f;
            Vector3 end = start + forward * corridorLength;

            Vector3 a = start - right * halfWidth;
            Vector3 b = start + right * halfWidth;
            Vector3 c = end + right * halfWidth;
            Vector3 d = end - right * halfWidth;

            Gizmos.color = Color.yellow;

            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
    }
}
