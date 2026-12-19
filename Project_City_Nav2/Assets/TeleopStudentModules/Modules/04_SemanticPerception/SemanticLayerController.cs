using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TeleopStudentModules
{
    // STUDENT 4 — Shows / hides semantic layers in BOTH the main view and the minimap.
    // Controls: clickable legend buttons on the minimap, or keys 1–4 (top row or numpad).
    // Each button is colored like its layer (= legend) and dims when the layer is OFF.
    // Objects labeled later, or that start/stop moving, follow the current layer settings.
    public sealed class SemanticLayerController : MonoBehaviour
    {
        public SemanticAutoLabeler labeler;   // found automatically
        public SemanticColorizer colorizer;   // found automatically (gives the button colors)

        [Header("Legend buttons on the minimap (found by name if empty)")]
        public Button roadButton;
        public Button buildingButton;
        public Button staticButton;
        public Button movingButton;

        [Header("Layer state (all ON at start)")]
        public bool showRoads = true;
        public bool showBuildings = true;
        public bool showStatic = true;
        public bool showMoving = true;

        void Start()
        {
            if (!labeler) labeler = FindObjectOfType<SemanticAutoLabeler>();
            if (!colorizer) colorizer = FindObjectOfType<SemanticColorizer>();

            // find the legend buttons by name if the links were lost (e.g. after importing the prefabs)
            if (!roadButton)     roadButton     = FindButton("BtnRoad");
            if (!buildingButton) buildingButton = FindButton("BtnBuilding");
            if (!staticButton)   staticButton   = FindButton("BtnStatic");
            if (!movingButton)   movingButton   = FindButton("BtnMoving");

            Hook(roadButton, ToggleRoads);
            Hook(buildingButton, ToggleBuildings);
            Hook(staticButton, ToggleStatic);
            Hook(movingButton, ToggleMoving);

            if (labeler)
            {
                labeler.TagAdded += ApplyTo;          // new object -> respect current layers
                labeler.DynamicChanged += ApplyTo;    // static <-> moving -> may change layer
            }

            showRoads = showBuildings = showStatic = showMoving = true;   // always start with all layers visible
            Apply();
        }

        void OnDestroy()
        {
            if (!labeler) return;
            labeler.TagAdded -= ApplyTo;
            labeler.DynamicChanged -= ApplyTo;
        }

        static void Hook(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b) b.onClick.AddListener(action);
        }

        static Button FindButton(string name)
        {
            GameObject g = GameObject.Find(name);
            return g ? g.GetComponent<Button>() : null;
        }

        void Update()
        {
            if (Pressed(1)) ToggleRoads();
            if (Pressed(2)) ToggleBuildings();
            if (Pressed(3)) ToggleStatic();
            if (Pressed(4)) ToggleMoving();
        }

        public void ToggleRoads()     { showRoads = !showRoads; Apply(); }
        public void ToggleBuildings() { showBuildings = !showBuildings; Apply(); }
        public void ToggleStatic()    { showStatic = !showStatic; Apply(); }
        public void ToggleMoving()    { showMoving = !showMoving; Apply(); }

        public void Apply()
        {
            if (!labeler) return;
            foreach (var group in labeler.byCategory)
                foreach (SemanticTag t in group.Value) ApplyTo(t);
            UpdateButtons();
        }

        // Show or hide one object according to its layer
        void ApplyTo(SemanticTag t)
        {
            if (!t) return;
            bool v = IsVisible(t);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = v;
        }

        bool IsVisible(SemanticTag t)
        {
            if (t.category == SemanticCategory.EgoVehicle) return true;   // never hide our car
            if (t.isDynamic) return showMoving;
            switch (t.category)
            {
                case SemanticCategory.Road:
                case SemanticCategory.Sidewalk: return showRoads;
                case SemanticCategory.Building: return showBuildings;
                default: return showStatic;   // props, parked cars, standing pedestrians
            }
        }

        // Legend look: full color = ON, faded = OFF
        void UpdateButtons()
        {
            if (!colorizer) return;
            Style(roadButton, colorizer.roadColor, showRoads);
            Style(buildingButton, colorizer.buildingColor, showBuildings);
            Style(staticButton, colorizer.staticColor, showStatic);
            Style(movingButton, colorizer.movingColor, showMoving);
        }

        static void Style(Button b, Color c, bool on)
        {
            if (!b) return;
            c.a = on ? 1f : 0.25f;
            b.image.color = c;
            Text label = b.GetComponentInChildren<Text>();
            if (label) label.color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }

        static bool Pressed(int n)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + n)) ||
                   Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0 + n));
#elif ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            switch (n)
            {
                case 1: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                case 2: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                case 3: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                case 4: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
            }
            return false;
#else
            return false;
#endif
        }
    }
}