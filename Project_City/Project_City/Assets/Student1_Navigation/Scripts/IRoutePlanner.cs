using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityNavigation
{
    // Computes a dense path (e.g. with the Nav2 planner via ROS 2) starting from the waypoints of a route.
    public interface IRoutePlanner
    {
        bool IsAvailable { get; }
        string StatusText { get; }
        void RequestPlan(WaypointPath path, Action<List<Vector3>> onPlanned, Action<string> onFailed);
        void Cancel();
    }
}
