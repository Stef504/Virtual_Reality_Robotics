using UnityEngine;
using RealisticStreetDropIns;

namespace RealisticStreetDropIns
{
    /// <summary>
    /// Shoots a fan arc of forward raycasts from the vehicle bumper. 
    /// Pauses StreetRouteMover when a car is detected ahead.
    /// </summary>
    [RequireComponent(typeof(StreetRouteMover_Mod))]
    public class CarFollowingSensor : MonoBehaviour
    {
        [Header("Sensor Configuration")]
        [Tooltip("Distance (in meters) to detect cars ahead and stop.")]
        public float followDistance = 4.0f;

        [Tooltip("Height offset above the ground to shoot the forward raycast.")]
        public float sensorHeight = 0.5f;

        [Tooltip("Distance forward from the car center to the front bumper.")]
        public float frontBumperOffset = 6.0f;

        [Header("Arc Sensor Settings")]
        [Tooltip("Number of raycast sensors in the arc.")]
        [Range(1, 15)]
        public int rayCount = 8;

        [Tooltip("Total horizontal field of view angle for the sensor arc (in degrees).")]
        [Range(5f, 210f)]
        public float sensorFOV = 180f;

        [Tooltip("Layer mask assigned to vehicle colliders.")]
        public LayerMask vehicleLayers;

        private StreetRouteMover_Mod mover;

        private bool isBlockedByCarAhead = false;

        void Start()
        {
            mover = GetComponent<StreetRouteMover_Mod>();
            if (mover == null)
            {
                Debug.LogError($"[CarFollowSensor] Missing StreetRouteMover on {gameObject.name}!");
            }
        }

        void Update()
        {
           if (!mover) return;

            Vector3 origin = transform.position 
                            + (Vector3.up * sensorHeight) 
                            + (transform.forward * frontBumperOffset);

            bool detectedCar = false;
            float minHitDistance = followDistance;

            float halfFOV = sensorFOV * 0.5f;
            float angleStep = rayCount > 1 ? sensorFOV / (rayCount - 1) : 0f;

            // Iterate across the arc from left (-halfFOV) to right (+halfFOV)
            for (int i = 0; i < rayCount; i++)
            {
                float currentAngle = (rayCount == 1) ? 0f : -halfFOV + (i * angleStep);
                Vector3 rayDirection = Quaternion.AngleAxis(currentAngle, Vector3.up) * transform.forward;

                bool hitSomething = Physics.Raycast(
                    origin, 
                    rayDirection, 
                    out RaycastHit hit, 
                    followDistance, 
                    vehicleLayers, 
                    QueryTriggerInteraction.Collide
                );

                // Verify hit object is NOT part of this car's own object hierarchy
                if (hitSomething && !hit.collider.transform.IsChildOf(transform))
                {
                    detectedCar = true;
                    if (hit.distance < minHitDistance)
                    {
                        minHitDistance = hit.distance;
                    }

                    // Draw Red line in Scene View up to the hit point
                    Debug.DrawRay(origin, rayDirection * hit.distance, Color.red, 0.1f);
                }
                else
                {
                    // Clear path: Draw Yellow line in Scene View
                    Debug.DrawRay(origin, rayDirection * followDistance, Color.yellow, 0.1f);
                }
            }

            if (detectedCar)
            {
                if (!isBlockedByCarAhead)
                {
                    isBlockedByCarAhead = true;
                    mover.PauseVehicle();
                }
            }
            else
            {
                if (isBlockedByCarAhead)
                {
                    isBlockedByCarAhead = false;
                    mover.ResumeVehicle();
                }
            }
        }
        void OnDrawGizmosSelected()
        {
            // Visual green/red arc sensors in Scene View when selected
            Vector3 origin = transform.position
                            + (Vector3.up * sensorHeight)
                            + (transform.forward * frontBumperOffset);

            Gizmos.color = isBlockedByCarAhead ? Color.red : Color.green;

            float halfFOV = sensorFOV * 0.5f;
            float angleStep = rayCount > 1 ? sensorFOV / (rayCount - 1) : 0f;

            for (int i = 0; i < rayCount; i++)
            {
                float currentAngle = (rayCount == 1) ? 0f : -halfFOV + (i * angleStep);
                Vector3 direction = Quaternion.AngleAxis(currentAngle, Vector3.up) * transform.forward;
                Gizmos.DrawLine(origin, origin + (direction * followDistance));
            }
        }
    }
}