using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CityNavigation
{
    // A route = a GameObject with this script; its children are the waypoints, in order.
    public class WaypointPath : MonoBehaviour
    {
        public string pathName = "New Route";
        public bool loop;
        public Color gizmoColor = Color.cyan;
        public float gizmoRadius = 0.8f;

        public int Count => transform.childCount;
        public Vector3 GetPoint(int index) => transform.GetChild(index).position;

#if UNITY_EDITOR
        // Right-click on the component -> "Add Waypoint": appends a child after the last one.
        [ContextMenu("Add Waypoint")]
        private void AddWaypoint()
        {
            var go = new GameObject("WP_" + Count);
            Undo.RegisterCreatedObjectUndo(go, "Add Waypoint");
            go.transform.SetParent(transform, false);
            go.transform.position = Count > 1
                ? transform.GetChild(Count - 2).position + transform.GetChild(Count - 2).forward * 5f
                : transform.position;
            Selection.activeGameObject = go;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = gizmoColor;
            for (int i = 0; i < Count; i++)
            {
                Vector3 p = GetPoint(i);
                Gizmos.DrawSphere(p, gizmoRadius);
                Handles.Label(p + Vector3.up * 1.2f, pathName + " #" + i);
                if (i > 0) Gizmos.DrawLine(GetPoint(i - 1), p);
            }
            if (loop && Count > 2) Gizmos.DrawLine(GetPoint(Count - 1), GetPoint(0));
        }
#endif
    }
}
