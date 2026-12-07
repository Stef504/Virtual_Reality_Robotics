using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TeleopStudentModules
{
    // STUDENT 4 — Switches the city between normal and semantic colors (key V).
    // Dark gray = road, Light gray = sidewalk, Blue = building, Green = static, Red = moving, White = our car.
    // The ground (roads + sidewalks in ONE mesh) uses the SemanticGround shader.
    // Objects labeled later, objects that start/stop moving, and models or materials created at
    // runtime by other scripts (e.g. traffic) are picked up automatically.
    public sealed class SemanticColorizer : MonoBehaviour
    {
        public SemanticAutoLabeler labeler;          // found automatically
        public bool semanticView = false;

        [Header("Semantic colors")]
        public Color roadColor     = new Color(0.29f, 0.31f, 0.32f);
        public Color sidewalkColor = new Color(0.82f, 0.82f, 0.84f);
        public Color buildingColor = new Color(0.18f, 0.44f, 0.82f);
        public Color staticColor   = new Color(0.18f, 0.66f, 0.31f);
        public Color movingColor   = new Color(0.88f, 0.23f, 0.23f);
        public Color egoColor      = Color.white;

        [Header("Ground (road vs sidewalk)")]
        public Shader groundShader;                  // found automatically: Student4/SemanticGround
        [Range(0f, 1f)] public float asphaltThreshold = 0.45f;   // tune live in Play mode

        [Header("Runtime refresh (models/materials created by other scripts)")]
        [Min(0.2f)] public float refreshInterval = 1f;

        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Renderer, Material[]> semanticArrays = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<SemanticTag, Material> tagMaterial = new Dictionary<SemanticTag, Material>();
        readonly List<Material> groundMats = new List<Material>();
        Shader unlit;
        float nextRefresh;

        void Start()
        {
            if (!labeler) labeler = FindObjectOfType<SemanticAutoLabeler>();
            if (!groundShader) groundShader = Shader.Find("Student4/SemanticGround");
            unlit = Shader.Find("Universal Render Pipeline/Unlit");

            foreach (var group in labeler.byCategory)
                foreach (SemanticTag tag in group.Value) Register(tag);

            labeler.TagAdded += Register;             // objects labeled later
            labeler.DynamicChanged += Recolor;        // static <-> moving
            Apply();
        }

        void OnDestroy()
        {
            if (!labeler) return;
            labeler.TagAdded -= Register;
            labeler.DynamicChanged -= Recolor;
        }

        // ---------- building the semantic materials ----------

        // One semantic material per labeled object (so it can be recolored alone)
        void Register(SemanticTag tag)
        {
            if (!tag || tagMaterial.ContainsKey(tag)) return;
            Material m = new Material(unlit);
            m.SetColor("_BaseColor", ColorFor(tag));
            tagMaterial[tag] = m;

            foreach (Renderer r in tag.GetComponentsInChildren<Renderer>(true))
                if (!originals.ContainsKey(r)) AddRenderer(tag, r, m);
        }

        // Saves a renderer's original materials and prepares its semantic version
        void AddRenderer(SemanticTag tag, Renderer r, Material m)
        {
            Material[] orig = r.sharedMaterials;
            originals[r] = orig;

            bool isGround = tag.category == SemanticCategory.Sidewalk && groundShader;
            Material sem = isGround ? MakeGroundMaterial(r) : m;
            Material[] arr = new Material[orig.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = sem;
            semanticArrays[r] = arr;
            if (semanticView) r.sharedMaterials = arr;   // new renderer while semantic view is on
        }

        // Ground material: keeps the original texture, recolors it as road / sidewalk
        Material MakeGroundMaterial(Renderer r)
        {
            Material g = new Material(groundShader);
            Material src = r.sharedMaterial;
            if (src && src.mainTexture)
            {
                g.mainTexture = src.mainTexture;
                g.mainTextureScale = src.mainTextureScale;
                g.mainTextureOffset = src.mainTextureOffset;
            }
            g.SetColor("_RoadColor", roadColor);
            g.SetColor("_SidewalkColor", sidewalkColor);
            groundMats.Add(g);
            return g;
        }

        // An object started or stopped moving: change its color (red <-> green)
        void Recolor(SemanticTag tag)
        {
            if (tag && tagMaterial.TryGetValue(tag, out Material m)) m.SetColor("_BaseColor", ColorFor(tag));
        }

        Color ColorFor(SemanticTag t)
        {
            if (t.category == SemanticCategory.EgoVehicle) return egoColor;
            if (t.isDynamic) return movingColor;
            if (t.category == SemanticCategory.Road) return roadColor;
            if (t.category == SemanticCategory.Sidewalk) return sidewalkColor;
            if (t.category == SemanticCategory.Building) return buildingColor;
            return staticColor;
        }

        // ---------- every frame ----------

        void Update()
        {
            if (Time.time >= nextRefresh) { nextRefresh = Time.time + refreshInterval; RefreshRenderers(); }
            if (VPressed()) { semanticView = !semanticView; Apply(); }
            foreach (Material g in groundMats) g.SetFloat("_Threshold", asphaltThreshold);  // live tuning
        }

        // Other scripts may create a car model or change materials at runtime:
        // pick up new renderers and re-apply the current view so everything stays colored.
        void RefreshRenderers()
        {
            foreach (var kv in tagMaterial)
            {
                SemanticTag tag = kv.Key;
                if (!tag) continue;
                foreach (Renderer r in tag.GetComponentsInChildren<Renderer>(true))
                    if (!originals.ContainsKey(r)) AddRenderer(tag, r, kv.Value);
            }
            if (semanticView) SetMaterials(true);
        }

        // ---------- switching views ----------

        public void Apply() { SetMaterials(semanticView); }

        // true = semantic colors, false = original materials (also used by the minimap)
        public void SetMaterials(bool semantic)
        {
            foreach (var kv in originals)
            {
                Renderer r = kv.Key;
                if (!r) continue;
                r.sharedMaterials = semantic ? semanticArrays[r] : kv.Value;
            }
        }

        static bool VPressed()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.V);
#elif ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
            return false;
#endif
        }
    }
}