using CityNavigation.Ros;
using DriveReadyCoupe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityNavigation
{
    public static class Nav2SceneSetup
    {
        [MenuItem("Tools/Student1/Setup Nav2 Planner on Car")]
        private static void Setup()
        {
            DriveReadyCarController car = FindCar();
            if (!car)
            {
                EditorUtility.DisplayDialog("Nav2 setup", "No DriveReadyCarController found in the scene.", "OK");
                return;
            }

            GameObject go = car.gameObject;
            var nav = GetOrAdd<AutonomousNavigationController>(go);
            GetOrAdd<ObstacleDetector>(go);
            GetOrAdd<RosClockPublisher>(go);
            GetOrAdd<RosOdomTfPublisher>(go);
            var planner = GetOrAdd<RosRoutePlanner>(go);

            var manager = Object.FindObjectOfType<PathManager>();
            if (manager)
            {
                // SerializedObject records the change as an override when the manager is inside a prefab instance.
                var so = new SerializedObject(manager);
                so.FindProperty("vehicle").objectReferenceValue = nav;
                so.FindProperty("planner").objectReferenceValue = planner;
                so.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("Nav2 setup completed on '" + go.name + "'" +
                      (manager ? "." : ". PathManager not found: assign its Planner field manually."));
        }

        private static DriveReadyCarController FindCar()
        {
            if (Selection.activeGameObject)
            {
                var selected = Selection.activeGameObject.GetComponentInParent<DriveReadyCarController>();
                if (selected) return selected;
            }
            DriveReadyCarController first = null;
            foreach (var c in Object.FindObjectsOfType<DriveReadyCarController>())
            {
                if (c.name == "Pilot_Car") return c;
                if (!first) first = c;
            }
            return first;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c ? c : Undo.AddComponent<T>(go);
        }
    }
}
