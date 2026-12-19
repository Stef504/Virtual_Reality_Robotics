using CityNavigation;
using UnityEngine;

namespace TeleopStudentModules
{
    // Bridge between Student 3 (pedestrian detection) and Student 1 (navigation).
    // Turns the pedestrian safety zone into a speed limit sent through IVehicleSpeedLimiter, so the navigation logic is
    // never replaced: the car slows down while a pedestrian is in the driving corridor and stops inside the stop distance.
    // The detector measures from the car centre, so warningDistance/stopDistance are applied from the front bumper.
    [RequireComponent(typeof(PedestrianDetector))]
    public sealed class PedestrianSpeedLimiter : MonoBehaviour
    {
        public PedestrianDetector detector;

        [Tooltip("Component implementing IVehicleSpeedLimiter (AutonomousNavigationController). Found on the detector's car if empty.")]
        public MonoBehaviour vehicle;

        [Tooltip("Distance from the car centre to the front bumper (Pilot_Car: about 3 m).")]
        public float frontBumperOffset = 3f;

        [Header("Status")]
        [Range(0f, 1f)] public float appliedFactor = 1f;

        private IVehicleSpeedLimiter limiter;

        private void Reset() => detector = GetComponent<PedestrianDetector>();

        private void Start()
        {
            if (!detector) detector = GetComponent<PedestrianDetector>();
            limiter = vehicle as IVehicleSpeedLimiter;
            if (limiter == null && detector && detector.pilotCar)
                limiter = detector.pilotCar.GetComponent<IVehicleSpeedLimiter>();
            if (limiter == null)
                Debug.LogWarning("PedestrianSpeedLimiter: no IVehicleSpeedLimiter found. Run Tools > Student1 > Setup Nav2 Planner on Car, then Tools > Student3 > Connect Pedestrian Safety to Car.");
        }

        private void LateUpdate()
        {
            if (limiter == null || !detector) return;

            float factor = 1f;
            if (detector.corridorPedestrianCount > 0)
            {
                float distance = detector.nearestPedestrianDistance - frontBumperOffset;
                float stop = detector.stopDistance;
                float warn = Mathf.Max(detector.warningDistance, stop + 0.01f);
                factor = Mathf.Clamp01(Mathf.InverseLerp(stop, warn, distance));
            }

            appliedFactor = factor;
            if (factor >= 1f) limiter.ClearSpeedLimit(this);
            else limiter.SetSpeedLimit(this, factor);
        }

        private void OnDisable() => limiter?.ClearSpeedLimit(this);
    }
}
