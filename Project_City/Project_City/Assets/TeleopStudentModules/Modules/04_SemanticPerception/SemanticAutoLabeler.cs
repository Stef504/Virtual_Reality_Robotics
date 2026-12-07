using System;
using System.Collections.Generic;
using UnityEngine;

namespace TeleopStudentModules
{
    // STUDENT 4 — Automatically gives a semantic category to every object in the scene.
    //  * city_map parts: classified by NAME prefix (BD_ = sidewalk/ground, RD_/Intersection = road,
    //    Filler_/LM_/Projects/FFactory = building) or by building keywords
    //  * objects outside city_map: vehicles / pedestrians / buildings found by NAME keywords
    //    (or a known movement script), wherever they are in the Hierarchy
    //  * folders of actors (e.g. Traffic_Scenario_1) are looked inside; ONE car whose parts are
    //    named "car..." is labeled as a whole (parts close together = one object)
    //  * dynamic = the object REALLY MOVES: the centre of its visible meshes is tracked,
    //    so it also works for animated / root-motion characters, whatever script moves them
    //  * the scene is rescanned every few seconds, so objects added by other modules are labeled too
    //  * vehicles, pedestrians, buildings and props also get a SemanticSceneLabel (panel 04 list)
    [DefaultExecutionOrder(-100)]
    public sealed class SemanticAutoLabeler : MonoBehaviour
    {
        [Header("Scene references (found automatically if empty)")]
        public Transform cityRoot;     // "city_map"
        public Transform egoVehicle;   // "Pilot_Car"

        [Header("city_map parts: name prefixes")]
        public string[] sidewalkPrefixes = { "BD_" };
        public string[] roadPrefixes = { "RD_", "Intersection" };
        public string[] buildingPrefixes = { "Filler_", "LM_", "Projects", "FFactory" };

        [Header("Other objects: name keywords (lower case, 'contains')")]
        public string[] vehicleKeywords = { "car", "vehicle", "truck", "taxi", "van", "traffic", "spectralgt" };
        public string[] pedestrianKeywords = { "pedestrian", "person", "human", "walker", "oldman" };
        public string[] buildingKeywords = { "building", "house", "apartment", "tower", "skyscraper", "office", "shop", "filler_", "lm_" };

        [Header("Folders of actors (looked inside, not labeled themselves)")]
        public string[] groupKeywords = { "scenario", "group", "manager", "spawner", "system", "folder" };
        [Min(1f)] public float groupSpread = 8f;          // actor children further apart than this = separate actors

        [Header("Dynamic detection")]
        public string[] movingScriptNames = { "StreetRouteMover", "WalkingPedestrian" };
        [Min(0.01f)] public float moveThreshold = 0.1f;   // metres per check that count as "moving"
        [Min(0.05f)] public float checkInterval = 0.25f;  // seconds between position checks
        [Min(0f)] public float stayDynamicFor = 5f;       // stays "moving" this long after stopping (red lights)

        [Header("Objects added later")]
        [Min(0.5f)] public float rescanInterval = 2f;     // seconds between scene rescans
        public bool logSummary = true;

        // All tagged objects, grouped by category (used by colorizer, minimap and layers)
        public readonly Dictionary<SemanticCategory, List<SemanticTag>> byCategory =
            new Dictionary<SemanticCategory, List<SemanticTag>>();

        public event Action<SemanticTag> TagAdded;        // a new object was labeled
        public event Action<SemanticTag> DynamicChanged;  // an object switched static <-> moving

        readonly HashSet<SemanticTag> known = new HashSet<SemanticTag>();
        readonly List<SemanticTag> actors = new List<SemanticTag>();      // vehicles + pedestrians
        readonly Dictionary<SemanticTag, Vector3> lastPos = new Dictionary<SemanticTag, Vector3>();
        readonly Dictionary<SemanticTag, float> lastMoveTime = new Dictionary<SemanticTag, float>();
        float nextCheck, nextRescan;

        void Awake()
        {
            if (!cityRoot)   { GameObject g = GameObject.Find("city_map");  if (g) cityRoot = g.transform; }
            if (!egoVehicle) { GameObject g = GameObject.Find("Pilot_Car"); if (g) egoVehicle = g.transform; }

            LabelCity(true);
            ScanScene();
            if (logSummary) LogSummary();
            nextRescan = Time.time + rescanInterval;
        }

        void Update()
        {
            if (Time.time >= nextCheck) { nextCheck = Time.time + checkInterval; UpdateMotion(); }
            if (Time.time >= nextRescan)
            {
                nextRescan = Time.time + rescanInterval;
                int before = known.Count;
                LabelCity(false);
                ScanScene();
                if (logSummary && known.Count > before)
                    Debug.Log("[Semantic] Rescan: " + (known.Count - before) + " new object(s) labeled");
            }
        }

        // ---------- 1) city_map parts ----------
        void LabelCity(bool logUnknown)
        {
            if (!cityRoot) { if (logUnknown) Debug.LogWarning("[Semantic] city_map not found"); return; }
            List<string> unknown = new List<string>();
            foreach (Transform part in cityRoot)
            {
                SemanticTag existing = part.GetComponent<SemanticTag>();
                if (existing && known.Contains(existing)) continue;    // already labeled

                SemanticCategory c = ClassifyCityPart(part.name);
                if (c == SemanticCategory.Unknown) { c = SemanticCategory.StaticObject; unknown.Add(part.name); }
                Tag(part.gameObject, c, false);
                if (c == SemanticCategory.Building || c == SemanticCategory.StaticObject)
                    AddPanelLabel(part.gameObject, c + " · " + part.name, false);
            }
            if (logUnknown && unknown.Count > 0)
                Debug.Log("[Semantic] Treated as StaticObject (no rule matched): " + string.Join(", ", unknown));
        }

        SemanticCategory ClassifyCityPart(string n)
        {
            foreach (string p in sidewalkPrefixes) if (n.StartsWith(p)) return SemanticCategory.Sidewalk;
            foreach (string p in roadPrefixes)     if (n.StartsWith(p)) return SemanticCategory.Road;
            foreach (string p in buildingPrefixes) if (n.StartsWith(p)) return SemanticCategory.Building;
            string low = n.ToLowerInvariant();
            if (Contains(low, buildingKeywords)) return SemanticCategory.Building;
            if (Contains(low, vehicleKeywords)) return SemanticCategory.StaticObject;   // e.g. SportsCar prop
            return SemanticCategory.Unknown;
        }

        // ---------- 2) everything outside city_map ----------
        void ScanScene()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                LabelObject(root.transform);
        }

        void LabelObject(Transform t)
        {
            if (t == cityRoot) return;                                  // handled by LabelCity
            if (t is RectTransform) return;                             // UI, not part of the city
            SemanticTag existing = t.GetComponent<SemanticTag>();
            if (existing && known.Contains(existing)) return;           // already labeled (with its children)
            if (t == egoVehicle) { Tag(t.gameObject, SemanticCategory.EgoVehicle, true); return; }

            string n = t.name.ToLowerInvariant();
            bool scripted = HasMovingScript(t.gameObject);

            // a folder of cars/pedestrians is not itself an actor: look inside it instead
            if (HasRenderer(t) && !IsGroupOfActors(t))
            {
                if (Contains(n, pedestrianKeywords))
                { AddActor(t, SemanticCategory.Pedestrian, "Pedestrian", scripted || n.Contains("walking")); return; }
                if (scripted || Contains(n, vehicleKeywords))
                { AddActor(t, SemanticCategory.Vehicle, "Vehicle", scripted || n.Contains("moving")); return; }
                if (Contains(n, buildingKeywords))
                {
                    Tag(t.gameObject, SemanticCategory.Building, false);
                    AddPanelLabel(t.gameObject, "Building · " + t.name, false);
                    return;
                }
            }
            foreach (Transform child in t) LabelObject(child);
        }

        // Folder of cars/pedestrians (look inside) vs ONE car whose parts are named "car..." (label as a whole)
        bool IsGroupOfActors(Transform t)
        {
            if (Contains(t.name.ToLowerInvariant(), groupKeywords)) return true;   // e.g. Traffic_Scenario_1

            List<Vector3> centers = new List<Vector3>();
            foreach (Transform c in t)
            {
                string n = c.name.ToLowerInvariant();
                if (!HasMovingScript(c.gameObject) && !Contains(n, vehicleKeywords) && !Contains(n, pedestrianKeywords)) continue;
                Renderer r = c.GetComponentInChildren<Renderer>();
                centers.Add(r ? r.bounds.center : c.position);
            }
            if (centers.Count < 2) return false;

            // actor children far apart = a folder of separate actors; close together = parts of one car
            for (int i = 0; i < centers.Count; i++)
                for (int j = i + 1; j < centers.Count; j++)
                    if (Vector3.Distance(centers[i], centers[j]) > groupSpread) return true;
            return false;
        }

        void AddActor(Transform t, SemanticCategory c, string kind, bool startsDynamic)
        {
            SemanticTag tag = Tag(t.gameObject, c, startsDynamic);
            AddPanelLabel(t.gameObject, kind + " · " + t.name, startsDynamic);
            if (actors.Contains(tag)) return;
            actors.Add(tag);
            lastPos[tag] = VisiblePosition(tag);
            lastMoveTime[tag] = startsDynamic ? Time.time : -1000f;
        }

        // ---------- 3) dynamic = really moving ----------
        void UpdateMotion()
        {
            for (int i = actors.Count - 1; i >= 0; i--)
            {
                SemanticTag tag = actors[i];
                if (!tag) { actors.RemoveAt(i); continue; }            // object was destroyed

                Vector3 p = VisiblePosition(tag);                      // body position (works with animations)
                if ((p - lastPos[tag]).sqrMagnitude > moveThreshold * moveThreshold) lastMoveTime[tag] = Time.time;
                lastPos[tag] = p;

                bool dynamic = Time.time - lastMoveTime[tag] <= stayDynamicFor;
                if (dynamic == tag.isDynamic) continue;

                tag.isDynamic = dynamic;
                SemanticSceneLabel label = tag.GetComponent<SemanticSceneLabel>();
                if (label) label.manuallyMarkedMoving = dynamic;
                DynamicChanged?.Invoke(tag);                            // colorizer + layers update
            }
        }

        // Centre of the object's visible meshes: follows animated bodies even if the root doesn't move
        static Vector3 VisiblePosition(SemanticTag tag)
        {
            Renderer r = tag.GetComponentInChildren<Renderer>();
            return r ? r.bounds.center : tag.transform.position;
        }

        // ---------- helpers ----------
        bool HasMovingScript(GameObject go)
        {
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
            {
                if (!mb) continue;
                string typeName = mb.GetType().Name;
                foreach (string s in movingScriptNames) if (typeName == s) return true;
            }
            return false;
        }

        static bool HasRenderer(Transform t) { return t.GetComponentInChildren<Renderer>() != null; }

        static bool Contains(string lowerName, string[] keywords)
        {
            foreach (string k in keywords) if (k.Length > 0 && lowerName.Contains(k.ToLowerInvariant())) return true;
            return false;
        }

        SemanticTag Tag(GameObject go, SemanticCategory c, bool dynamic)
        {
            SemanticTag tag = go.GetComponent<SemanticTag>();
            if (!tag) tag = go.AddComponent<SemanticTag>();
            if (known.Contains(tag)) return tag;

            tag.category = c;
            tag.isDynamic = dynamic;
            known.Add(tag);
            if (!byCategory.ContainsKey(c)) byCategory[c] = new List<SemanticTag>();
            byCategory[c].Add(tag);
            TagAdded?.Invoke(tag);                                      // colorizer + layers update
            return tag;
        }

        // Starter-kit label so the object shows in panel 04, placed at the centre of its meshes
        void AddPanelLabel(GameObject go, string text, bool moving)
        {
            SemanticSceneLabel label = go.GetComponent<SemanticSceneLabel>();
            if (!label) label = go.AddComponent<SemanticSceneLabel>();
            label.objectLabel = text;
            label.manuallyMarkedMoving = moving;

            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                label.localLabelOffset = go.transform.InverseTransformPoint(b.center);
            }
        }

        void LogSummary()
        {
            string s = "[Semantic] Labeled objects → ";
            foreach (KeyValuePair<SemanticCategory, List<SemanticTag>> kv in byCategory)
            {
                int dyn = 0;
                foreach (SemanticTag t in kv.Value) if (t && t.isDynamic) dyn++;
                s += kv.Key + ": " + kv.Value.Count + (dyn > 0 ? " (" + dyn + " moving)" : "") + "   ";
            }
            Debug.Log(s);
        }
    }
}