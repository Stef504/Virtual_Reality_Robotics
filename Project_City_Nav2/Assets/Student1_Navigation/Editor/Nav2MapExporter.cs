using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DriveReadyCoupe;
using UnityEditor;
using UnityEngine;

namespace CityNavigation
{
    // Rasterizes the static colliders of the scene into an occupancy map (PNG + YAML) for Nav2's map_server.
    // Free = there is ground at road height and no obstacle between obstacleMin and obstacleMax above it.
    public class Nav2MapExporter : EditorWindow
    {
        private Transform car;
        private Vector2 centerXZ;
        private float sizeX = 300f;
        private float sizeZ = 300f;
        private float scanRadius = 800f;
        private float scanStep = 3f;
        private float cityMargin = 5f;
        private float resolution = 0.25f;
        private float groundY;
        private float groundTolerance = 0.15f;
        private float obstacleMin = 0.4f;
        private float obstacleMax = 2.5f;
        private string mapName = "city_map";
        private string outputFolder;

        private static readonly string[] DynamicTypeNames = { "StreetRouteMover", "WalkingPedestrian", "DriveReadyCarController" };
        private readonly Dictionary<Collider, bool> dynamicCache = new Dictionary<Collider, bool>();
        private readonly RaycastHit[] rayHits = new RaycastHit[16];
        private readonly Collider[] overlaps = new Collider[32];

        [MenuItem("Tools/Student1/Export Nav2 Map")]
        private static void Open() => GetWindow<Nav2MapExporter>("Nav2 Map Export");

        private void OnEnable()
        {
            outputFolder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ROS2_Nav2", "city_nav2", "maps");
            var c = FindObjectOfType<DriveReadyCarController>();
            if (c)
            {
                car = c.transform;
                centerXZ = new Vector2(car.position.x, car.position.z);
                UseCarAsCenter();
            }
            SceneView.duringSceneGui += DrawArea;
        }

        private void OnDisable() => SceneView.duringSceneGui -= DrawArea;

        private void OnGUI()
        {
            car = (Transform)EditorGUILayout.ObjectField("Car", car, typeof(Transform), true);
            groundTolerance = EditorGUILayout.FloatField("Ground height tolerance (m)", groundTolerance);
            scanRadius = EditorGUILayout.FloatField("Scan radius (m)", scanRadius);
            if (GUILayout.Button("Detect ground height and fit area to the city", GUILayout.Height(28))) FitToCity();

            EditorGUILayout.Space();
            centerXZ = EditorGUILayout.Vector2Field("Center (Unity X, Z)", centerXZ);
            sizeX = EditorGUILayout.FloatField("Extent along X (m)", sizeX);
            sizeZ = EditorGUILayout.FloatField("Extent along Z (m)", sizeZ);
            resolution = EditorGUILayout.FloatField("Resolution (m/pixel)", resolution);

            EditorGUILayout.Space();
            groundY = EditorGUILayout.FloatField("Road height (Y)", groundY);
            obstacleMin = EditorGUILayout.FloatField("Obstacle: min height (m)", obstacleMin);
            obstacleMax = EditorGUILayout.FloatField("Obstacle: max height (m)", obstacleMax);
            mapName = EditorGUILayout.TextField("File name", mapName);
            outputFolder = EditorGUILayout.TextField("Output folder", outputFolder);

            int cols = Mathf.CeilToInt(sizeZ / resolution);
            int rows = Mathf.CeilToInt(sizeX / resolution);
            EditorGUILayout.HelpBox(cols + " x " + rows + " pixels. The area is the yellow rectangle in the Scene view. " +
                "Objects with StreetRouteMover/WalkingPedestrian/Rigidbody are treated as dynamic and excluded.", MessageType.Info);

            if (GUILayout.Button("Export map", GUILayout.Height(30))) Export();
        }

        private void UseCarAsCenter()
        {
            if (!car) return;
            groundY = car.position.y;
            RaycastHit[] hits = Physics.RaycastAll(car.position + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(car) || h.distance >= best) continue;
                best = h.distance;
                groundY = h.point.y;
            }
            Repaint();
        }

        private void FitToCity()
        {
            if (!car) { Debug.LogWarning("Assign the car: the scan starts from its position."); return; }
            UseCarAsCenter();
            Physics.SyncTransforms();
            dynamicCache.Clear();

            int n = Mathf.CeilToInt(2f * scanRadius / scanStep);
            float x0 = car.position.x - scanRadius;
            float z0 = car.position.z - scanRadius;
            var ground = new bool[n * n];
            for (int i = 0; i < n; i++)
            {
                if (i % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("City scan", "Looking for ground...", i / (float)n))
                {
                    EditorUtility.ClearProgressBar();
                    return;
                }
                for (int j = 0; j < n; j++)
                    ground[i * n + j] = HasGround(x0 + (i + 0.5f) * scanStep, z0 + (j + 0.5f) * scanStep);
            }
            EditorUtility.ClearProgressBar();

            // Only the ground connected to the car's cell: isolated outer parts are left out.
            int start = Mathf.Clamp((int)(scanRadius / scanStep), 0, n - 1) * n + Mathf.Clamp((int)(scanRadius / scanStep), 0, n - 1);
            if (!ground[start])
            {
                Debug.LogWarning("No ground under the car at the detected height: check the car position and the tolerance.");
                return;
            }

            var visited = new bool[n * n];
            var queue = new Queue<int>();
            queue.Enqueue(start);
            visited[start] = true;
            int minI = n, maxI = 0, minJ = n, maxJ = 0;
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int i = cell / n, j = cell % n;
                minI = Mathf.Min(minI, i); maxI = Mathf.Max(maxI, i);
                minJ = Mathf.Min(minJ, j); maxJ = Mathf.Max(maxJ, j);
                for (int d = 0; d < 4; d++)
                {
                    int ni = i + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int nj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                    int next = ni * n + nj;
                    if (visited[next] || !ground[next]) continue;
                    visited[next] = true;
                    queue.Enqueue(next);
                }
            }

            float minX = x0 + minI * scanStep - cityMargin;
            float maxX = x0 + (maxI + 1) * scanStep + cityMargin;
            float minZ = z0 + minJ * scanStep - cityMargin;
            float maxZ = z0 + (maxJ + 1) * scanStep + cityMargin;
            centerXZ = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
            sizeX = maxX - minX;
            sizeZ = maxZ - minZ;
            if (maxI == n - 1 || minI == 0 || maxJ == n - 1 || minJ == 0)
                Debug.LogWarning("The city reaches the edge of the scan area: increase the scan radius.");
            SceneView.RepaintAll();
            Repaint();
        }

        private void DrawArea(SceneView view)
        {
            Handles.color = Color.yellow;
            Vector3 c = new Vector3(centerXZ.x, groundY, centerXZ.y);
            Handles.DrawWireCube(c, new Vector3(sizeX, 0.1f, sizeZ));
            Handles.Label(c + new Vector3(-sizeX * 0.5f, 1f, -sizeZ * 0.5f), "Nav2 map area");
        }

        private void Export()
        {
            Physics.SyncTransforms();
            dynamicCache.Clear();

            int cols = Mathf.CeilToInt(sizeZ / resolution);
            int rows = Mathf.CeilToInt(sizeX / resolution);
            // Unity (x, z) -> ROS (x_ros = z, y_ros = -x): columns follow Z, rows follow X.
            float originX = centerXZ.y - cols * resolution * 0.5f;
            float originY = -centerXZ.x - rows * resolution * 0.5f;

            var pixels = new Color32[cols * rows];
            int freeCount = 0;
            bool cancelled = false;

            for (int row = 0; row < rows && !cancelled; row++)
            {
                if (row % 20 == 0)
                    cancelled = EditorUtility.DisplayCancelableProgressBar("Nav2 map", "Rasterizzazione...", row / (float)rows);
                for (int col = 0; col < cols; col++)
                {
                    float xRos = originX + (col + 0.5f) * resolution;
                    float yRos = originY + (row + 0.5f) * resolution;
                    bool free = IsFree(-yRos, xRos);
                    byte v = free ? (byte)254 : (byte)0;
                    pixels[row * cols + col] = new Color32(v, v, v, 255);
                    if (free) freeCount++;
                }
            }
            EditorUtility.ClearProgressBar();
            if (cancelled) return;

            var tex = new Texture2D(cols, rows, TextureFormat.RGB24, false);
            tex.SetPixels32(pixels);
            Directory.CreateDirectory(outputFolder);
            File.WriteAllBytes(Path.Combine(outputFolder, mapName + ".png"), tex.EncodeToPNG());
            DestroyImmediate(tex);

            CultureInfo inv = CultureInfo.InvariantCulture;
            var yaml = new StringBuilder();
            yaml.AppendLine("image: " + mapName + ".png");
            yaml.AppendLine("mode: trinary");
            yaml.AppendLine("resolution: " + resolution.ToString("0.####", inv));
            yaml.AppendLine("origin: [" + originX.ToString("0.###", inv) + ", " + originY.ToString("0.###", inv) + ", 0.0]");
            yaml.AppendLine("negate: 0");
            yaml.AppendLine("occupied_thresh: 0.65");
            yaml.AppendLine("free_thresh: 0.25");
            File.WriteAllText(Path.Combine(outputFolder, mapName + ".yaml"), yaml.ToString());

            Debug.Log("Map " + cols + "x" + rows + " exported to " + outputFolder + " - free cells: " +
                      (100f * freeCount / (cols * rows)).ToString("0.0") + "%");
            if (car && !IsFree(car.position.x, car.position.z))
                Debug.LogWarning("The cell under the car is occupied: check road height, tolerance and obstacle heights.");
        }

        private bool IsFree(float ux, float uz)
        {
            if (!HasGround(ux, uz)) return false;

            // Static obstacles in the volume above the cell.
            float centerY = groundY + (obstacleMin + obstacleMax) * 0.5f;
            var extents = new Vector3(resolution * 0.5f, (obstacleMax - obstacleMin) * 0.5f, resolution * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(new Vector3(ux, centerY, uz), extents, overlaps,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!IsDynamic(overlaps[i])) return false;
            return true;
        }

        // Ground at road height (excludes grass, raised sidewalks, empty space).
        private bool HasGround(float ux, float uz)
        {
            int hitCount = Physics.RaycastNonAlloc(new Vector3(ux, groundY + 1f, uz), Vector3.down, rayHits, 2f,
                ~0, QueryTriggerInteraction.Ignore);
            bool ground = false;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                if (IsDynamic(rayHits[i].collider) || rayHits[i].distance >= bestDist) continue;
                bestDist = rayHits[i].distance;
                ground = Mathf.Abs(rayHits[i].point.y - groundY) <= groundTolerance;
            }
            return ground;
        }

        private bool IsDynamic(Collider c)
        {
            if (dynamicCache.TryGetValue(c, out bool cached)) return cached;
            bool dynamic = c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic;
            if (!dynamic)
            {
                foreach (var mb in c.GetComponentsInParent<MonoBehaviour>(true))
                {
                    if (mb && System.Array.IndexOf(DynamicTypeNames, mb.GetType().Name) >= 0) { dynamic = true; break; }
                }
            }
            dynamicCache[c] = dynamic;
            return dynamic;
        }
    }
}
