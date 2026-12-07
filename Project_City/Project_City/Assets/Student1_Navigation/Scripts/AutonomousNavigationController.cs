using System;
using System.Collections.Generic;
using DriveReadyCoupe;
using UnityEngine;

namespace CityNavigation
{
    // Drives the car along a list of points (a dense path computed by an external planner such as Nav2).
    // Disabling the component gives back manual control.
    [RequireComponent(typeof(DriveReadyCarController), typeof(Rigidbody))]
    public class AutonomousNavigationController : MonoBehaviour, IVehicleSpeedLimiter
    {
        [Header("Speed (m/s)")]
        public float cruiseSpeed = 8f;
        [Range(0, 1)] public float cornerSlowdown = 0.6f;
        [Tooltip("Minimum target speed while the car is pulling away from a standstill.")]
        public float launchSpeed = 5f;
        [Tooltip("Throttle per m/s of speed error: higher = full throttle sooner when accelerating.")]
        public float throttleGain = 1f;

        [Header("Path following")]
        [Tooltip("Distance from the car of the path point to steer towards.")]
        public float lookaheadDistance = 5f;
        [Tooltip("Distance from the last path point at which the route counts as completed.")]
        public float arrivalRadius = 3f;
        public float finalBrakeDistance = 10f;
        public float fullSteerAngle = 35f;

        [Header("Obstacle avoidance")]
        public ObstacleDetector detector;
        public float stopDistance = 4f;
        public float slowDistance = 14f;
        public float avoidanceWeight = 1.2f;

        public int TargetIndex { get; private set; }
        public bool IsRunning { get; private set; }
        public float CurrentSpeed => body ? Vector3.Dot(body.velocity, transform.forward) : 0f;
        public event Action PathCompleted;

        private DriveReadyCarController car;
        private Rigidbody body;
        private readonly Dictionary<object, float> speedLimits = new Dictionary<object, float>();
        private readonly List<Vector3> points = new List<Vector3>();
        private bool loopRoute;

        private void Awake()
        {
            car = GetComponent<DriveReadyCarController>();
            body = GetComponent<Rigidbody>();
            if (!detector) detector = GetComponentInChildren<ObstacleDetector>();
        }

        private void OnEnable() { car.externalControl = true; Hold(); }
        private void OnDisable() { if (car) car.externalControl = false; }

        // Starts following the path from the point closest to the car.
        public void StartPoints(IList<Vector3> path, bool loop)
        {
            if (path == null || path.Count == 0) { Debug.LogWarning("Empty path."); return; }
            points.Clear();
            points.AddRange(path);
            loopRoute = loop;

            float best = float.PositiveInfinity;
            TargetIndex = 0;
            for (int i = 0; i < points.Count; i++)
            {
                float d = Flat(points[i] - transform.position).sqrMagnitude;
                if (d < best) { best = d; TargetIndex = i; }
            }
            IsRunning = true;
        }

        public void StopNavigation() { IsRunning = false; }

        public void SetSpeedLimit(object source, float factor) => speedLimits[source] = Mathf.Clamp01(factor);
        public void ClearSpeedLimit(object source) => speedLimits.Remove(source);

        private void Update()
        {
            if (!IsRunning) { Hold(); return; }

            Vector3 toTarget = Flat(points[TargetIndex] - transform.position);
            for (int guard = 0; guard < points.Count && toTarget.magnitude < ReachDistance(); guard++)
            {
                if (!AdvanceTarget())
                {
                    IsRunning = false;
                    Hold();
                    PathCompleted?.Invoke();
                    return;
                }
                toTarget = Flat(points[TargetIndex] - transform.position);
            }

            float angle = Vector3.SignedAngle(Flat(transform.forward), toTarget, Vector3.up);
            float steer = Mathf.Clamp(angle / fullSteerAngle, -1f, 1f);
            if (detector) steer = Mathf.Clamp(steer + detector.AvoidanceSteer * avoidanceWeight, -1f, 1f);

            float speed = cruiseSpeed * (1f - cornerSlowdown * Mathf.Clamp01(Mathf.Abs(angle) / 60f));
            if (CurrentSpeed < 1.5f) speed = Mathf.Max(speed, launchSpeed);
            if (!loopRoute && TargetIndex == points.Count - 1)
            {
                float remaining = Flat(points[points.Count - 1] - transform.position).magnitude;
                speed *= Mathf.Clamp01(remaining / finalBrakeDistance);
            }
            if (detector)
                speed *= Mathf.Clamp01(Mathf.InverseLerp(stopDistance, slowDistance, detector.FrontDistance));
            speed *= ExternalSpeedFactor();

            Drive(steer, speed);
        }

        // Steer towards a point ahead on the path; on the last point the arrival radius applies.
        private float ReachDistance()
        {
            return TargetIndex == points.Count - 1 ? arrivalRadius : lookaheadDistance;
        }

        private bool AdvanceTarget()
        {
            TargetIndex++;
            if (TargetIndex < points.Count) return true;
            if (!loopRoute) { TargetIndex = points.Count - 1; return false; }
            TargetIndex = 0;
            return true;
        }

        private float ExternalSpeedFactor()
        {
            float f = 1f;
            foreach (float v in speedLimits.Values) f = Mathf.Min(f, v);
            return f;
        }

        // Simple speed regulator: throttle below the target speed, brake above it (or when it must stop).
        private void Drive(float steer, float targetSpeed)
        {
            float error = targetSpeed - CurrentSpeed;
            bool stopping = targetSpeed < 0.05f;
            car.externalSteer = steer;
            car.externalThrottle = !stopping && error > 0f ? Mathf.Clamp01(error * throttleGain) : 0f;
            car.externalBrake = stopping ? Mathf.Abs(CurrentSpeed) > 0.1f : error < -0.5f;
        }

        private void Hold()
        {
            car.externalSteer = 0f;
            car.externalThrottle = 0f;
            car.externalBrake = true;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
