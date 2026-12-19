using System.Collections.Generic;
using UnityEngine;

namespace CityNavigation
{
    // List of the available routes and selection of the active one. Routes are planned by Nav2 (via IRoutePlanner).
    public class PathManager : MonoBehaviour
    {
        public AutonomousNavigationController vehicle;
        public List<WaypointPath> paths = new List<WaypointPath>();

        [Tooltip("Component implementing IRoutePlanner (RosRoutePlanner). Found automatically if left empty.")]
        public MonoBehaviour planner;

        public WaypointPath Selected { get; private set; }
        public IRoutePlanner Planner => planner as IRoutePlanner;
        public bool PlannerAvailable => Planner != null && Planner.IsAvailable;

        private void Awake()
        {
            if (paths.Count == 0) paths.AddRange(FindObjectsOfType<WaypointPath>());
            paths.Sort((a, b) => string.Compare(a.pathName, b.pathName, System.StringComparison.Ordinal));

            // Also replaces a field holding a component that is not an IRoutePlanner (e.g. a wrongly dragged GameObject).
            if (!(planner is IRoutePlanner))
            {
                planner = null;
                foreach (var behaviour in FindObjectsOfType<MonoBehaviour>())
                {
                    if (behaviour is IRoutePlanner) { planner = behaviour; break; }
                }
            }
            if (!vehicle) vehicle = FindObjectOfType<AutonomousNavigationController>();
        }

        // Returns false if the route could not be requested (Nav2 not available).
        public bool Select(int index)
        {
            if (index < 0 || index >= paths.Count) return false;
            if (!vehicle)
            {
                Debug.LogWarning("PathManager has no vehicle: add AutonomousNavigationController to the car (Tools > Student1 > Setup Nav2 Planner on Car).");
                return false;
            }
            if (!PlannerAvailable)
            {
                Debug.LogWarning("Nav2 is not available: start the ROS launch file and check the ROS connection.");
                return false;
            }

            WaypointPath chosen = paths[index];
            Selected = chosen;
            vehicle.StopNavigation();
            Planner.RequestPlan(chosen,
                plan => { if (Selected == chosen) vehicle.StartPoints(plan, chosen.loop); },
                reason => Debug.LogWarning("Nav2 planning failed: " + reason));
            return true;
        }

        public void CancelNavigation()
        {
            Selected = null;
            vehicle.StopNavigation();
            Planner?.Cancel();
        }
    }
}
