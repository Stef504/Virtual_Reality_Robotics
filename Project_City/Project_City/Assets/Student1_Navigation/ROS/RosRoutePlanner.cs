using System;
using System.Collections.Generic;
using RosMessageTypes.Geometry;
using RosMessageTypes.Nav;
using RosMessageTypes.Std;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using UnityEngine;

namespace CityNavigation.Ros
{
    // Sends the waypoints of a route to the route_planner node and receives the dense path computed by the Nav2 planner.
    public class RosRoutePlanner : MonoBehaviour, IRoutePlanner
    {
        public string routeTopic = "/unity/route";
        public string plannedPathTopic = "/unity/planned_path";
        public string statusTopic = "/unity/plan_status";
        public string mapFrame = "map";
        public float timeoutSeconds = 15f;
        public bool showPlan = true;

        private ROSConnection ros;
        private Action<List<Vector3>> onPlanned;
        private Action<string> onFailed;
        private bool waiting;
        private float requestTime;
        private string status = "ready";
        private LineRenderer line;

        public bool IsAvailable => ros != null && ros.HasConnectionThread && !ros.HasConnectionError;
        public string StatusText => IsAvailable ? status : "ROS not connected";

        private void Start()
        {
            ros = ROSConnection.GetOrCreateInstance();
            ros.RegisterPublisher<PathMsg>(routeTopic);
            ros.Subscribe<StringMsg>(statusTopic, OnStatus);
            ros.Subscribe<PathMsg>(plannedPathTopic, OnPlannedPath);
            CreateLine();
        }

        public void RequestPlan(WaypointPath path, Action<List<Vector3>> planned, Action<string> failed)
        {
            onPlanned = planned;
            onFailed = failed;
            waiting = true;
            requestTime = Time.time;
            status = "planning...";
            if (line) line.positionCount = 0;

            // First pose = actual car pose (position and heading), then all the waypoints.
            int count = 1 + path.Count + (path.loop ? 1 : 0);
            var poses = new PoseStampedMsg[count];
            poses[0] = MakePose(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            for (int i = 1; i < count; i++)
                poses[i] = MakePose(path.GetPoint((i - 1) % path.Count), Quaternion.identity);
            ros.Publish(routeTopic, new PathMsg(RosTime.Header(mapFrame), poses));
        }

        public void Cancel()
        {
            waiting = false;
            status = "cancelled";
            if (line) line.positionCount = 0;
        }

        private void Update()
        {
            if (waiting && Time.time - requestTime > timeoutSeconds) Fail("timeout");
        }

        private void OnStatus(StringMsg msg)
        {
            status = msg.data;
            if (waiting && msg.data.StartsWith("FAILED")) Fail(msg.data);
        }

        private void OnPlannedPath(PathMsg plan)
        {
            if (!waiting) return;
            waiting = false;

            var points = new List<Vector3>(plan.poses.Length);
            foreach (var pose in plan.poses) points.Add(pose.pose.position.From<FLU>());

            if (showPlan && line)
            {
                float y = transform.position.y + 0.3f;
                line.positionCount = points.Count;
                for (int i = 0; i < points.Count; i++) line.SetPosition(i, new Vector3(points[i].x, y, points[i].z));
            }
            onPlanned?.Invoke(points);
        }

        private PoseStampedMsg MakePose(Vector3 position, Quaternion rotation)
        {
            position.y = 0f;
            var p = position.To<FLU>();
            var q = rotation.To<FLU>();
            return new PoseStampedMsg(
                RosTime.Header(mapFrame),
                new PoseMsg(new PointMsg(p.x, p.y, p.z), new QuaternionMsg(q.x, q.y, q.z, q.w)));
        }

        private void Fail(string reason)
        {
            waiting = false;
            status = reason;
            onFailed?.Invoke(reason);
        }

        private void CreateLine()
        {
            var go = new GameObject("Nav2PlanLine");
            go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = line.endColor = Color.yellow;
            line.widthMultiplier = 0.6f;
            line.useWorldSpace = true;
            line.positionCount = 0;
        }
    }
}
