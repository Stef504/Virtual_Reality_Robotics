using UnityEngine;

namespace CityNavigation
{
    // IMGUI menu (no Canvas to set up): shown at start, shown again with "Change route".
    public class PathSelectionUI : MonoBehaviour
    {
        public PathManager manager;
        private bool showMenu = true;

        private void OnGUI()
        {
            if (!manager) return;
            string status = manager.Planner != null ? manager.Planner.StatusText : "no planner";

            if (showMenu)
            {
                GUILayout.BeginArea(new Rect(Screen.width / 2f - 150, Screen.height / 2f - 170, 300, 340), GUI.skin.box);
                GUILayout.Label("Select a route");
                GUILayout.Label("Nav2: " + status);
                for (int i = 0; i < manager.paths.Count; i++)
                {
                    if (GUILayout.Button(manager.paths[i].pathName, GUILayout.Height(32)) && manager.Select(i))
                        showMenu = false;
                }
                GUILayout.EndArea();
            }
            else
            {
                if (GUI.Button(new Rect(10, 10, 120, 28), "Change route"))
                {
                    manager.CancelNavigation();
                    showMenu = true;
                }
                GUI.Box(new Rect(10, 44, 260, 24), "Nav2: " + status);
            }
        }
    }
}
