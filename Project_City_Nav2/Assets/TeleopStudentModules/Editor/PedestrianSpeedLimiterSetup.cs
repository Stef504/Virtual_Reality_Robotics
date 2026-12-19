#if UNITY_EDITOR
using CityNavigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TeleopStudentModules.Editor
{
    public static class PedestrianSpeedLimiterSetup
    {
        [MenuItem("Tools/Student3/Connect Pedestrian Safety to Car")]
        private static void Setup()
        {
            var detector = Object.FindObjectOfType<PedestrianDetector>();
            if (!detector)
            {
                EditorUtility.DisplayDialog("Pedestrian safety", "No PedestrianDetector found in the scene.", "OK");
                return;
            }

            var nav = detector.pilotCar ? detector.pilotCar.GetComponent<AutonomousNavigationController>() : null;
            if (!nav)
            {
                EditorUtility.DisplayDialog("Pedestrian safety",
                    "The detector's Pilot Car has no AutonomousNavigationController.\n" +
                    "Run Tools > Student1 > Setup Nav2 Planner on Car first.", "OK");
                return;
            }

            var limiter = detector.GetComponent<PedestrianSpeedLimiter>();
            if (!limiter) limiter = Undo.AddComponent<PedestrianSpeedLimiter>(detector.gameObject);

            var so = new SerializedObject(limiter);
            so.FindProperty("detector").objectReferenceValue = detector;
            so.FindProperty("vehicle").objectReferenceValue = nav;
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(detector.gameObject.scene);
            Debug.Log("Pedestrian safety connected: '" + detector.name + "' -> '" + nav.name + "'. Save the scene.");
        }
    }
}
#endif
