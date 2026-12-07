using UnityEditor;
using UnityEngine;

namespace CityNavigation
{
    [CustomEditor(typeof(WaypointPath))]
    public class WaypointPathEditor : Editor
    {
        private static bool placing;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            placing = GUILayout.Toggle(placing, "Place waypoints: click in Scene view", "Button", GUILayout.Height(28));
            if (placing)
                EditorGUILayout.HelpBox("Left-click on the road in the Scene view to add a waypoint. " +
                    "Alt+click rotates the view. Turn the button off to go back to normal selection.", MessageType.Info);

            if (GUILayout.Button("Remove last waypoint"))
            {
                var path = (WaypointPath)target;
                if (path.Count > 0)
                    Undo.DestroyObjectImmediate(path.transform.GetChild(path.Count - 1).gameObject);
            }
            SceneView.RepaintAll();
        }

        private void OnSceneGUI()
        {
            if (!placing) return;
            Event e = Event.current;

            if (e.type == EventType.Layout)
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            bool found = TryGetGround(ray, out Vector3 point);

            if (found && e.type == EventType.Repaint)
            {
                Handles.color = Color.yellow;
                Handles.DrawWireDisc(point, Vector3.up, 1f);
            }

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                if (found) AddWaypoint((WaypointPath)target, point);
                else Debug.LogWarning("No collider under the cursor: the road needs a Collider.");
                e.Use();
            }
        }

        private static bool TryGetGround(Ray ray, out Vector3 point)
        {
            Physics.SyncTransforms();
            RaycastHit[] hits = Physics.RaycastAll(ray, 20000f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            point = default;
            foreach (RaycastHit h in hits)
            {
                if (h.normal.y < 0.5f || h.distance >= best) continue;
                best = h.distance;
                point = h.point;
            }
            return best < float.PositiveInfinity;
        }

        private static void AddWaypoint(WaypointPath path, Vector3 position)
        {
            var go = new GameObject("WP_" + path.Count);
            Undo.RegisterCreatedObjectUndo(go, "Add Waypoint");
            go.transform.SetParent(path.transform, false);
            go.transform.position = position;
        }
    }
}
