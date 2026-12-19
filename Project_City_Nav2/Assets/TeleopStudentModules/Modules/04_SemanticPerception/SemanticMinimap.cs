using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TeleopStudentModules
{
    // STUDENT 4 — Local top-down semantic map that follows the Pilot_Car (key N = show/hide).
    // The minimap camera ALWAYS sees semantic colors: materials are swapped only
    // while this camera renders (URP begin/endCameraRendering), so the main view can stay normal.
    public sealed class SemanticMinimap : MonoBehaviour
    {
        [Header("References")]
        public Camera minimapCamera;           // drag SemanticMinimapCamera
        public RawImage minimapImage;          // drag SemanticMinimapImage (its children: legend, title, marker)
        public Transform target;               // Pilot_Car (found automatically)
        public SemanticColorizer colorizer;    // found automatically

        [Header("View")]
        public float height = 100f;              // camera height above the car (m)
        [Min(5f)] public float viewRadius = 40f; // half-size of the visible area (m) -> 80 x 80 m map
        public bool rotateWithCar = false;       // true = car always points up (heading-up map)
        public bool alwaysSemantic = true;       // minimap uses semantic colors even if the main view is normal

        void Start()
        {
            // find the minimap UI by name if the link was lost (e.g. after importing the prefabs)
            if (!minimapImage) { GameObject g = GameObject.Find("SemanticMinimapImage"); if (g) minimapImage = g.GetComponent<RawImage>(); }
            if (!target) { GameObject g = GameObject.Find("Pilot_Car"); if (g) target = g.transform; }
            if (!colorizer) colorizer = FindObjectOfType<SemanticColorizer>();
            if (minimapCamera) minimapCamera.orthographic = true;   // top-down map = no perspective
        }

        // Subscribe to URP camera events to swap materials only for the minimap camera
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        void LateUpdate()
        {
            // Key N: hide/show the whole minimap object, including its children (legend, title, marker)
            if (TogglePressed() && minimapImage)
            {
                bool show = !minimapImage.gameObject.activeSelf;
                minimapImage.gameObject.SetActive(show);
                if (minimapCamera) minimapCamera.enabled = show;   // save GPU when hidden
            }
            if (!target || !minimapCamera) return;

            // Follow the car from above (LateUpdate = after the car has moved this frame)
            Vector3 p = target.position;
            minimapCamera.transform.position = new Vector3(p.x, p.y + height, p.z);
            float yaw = rotateWithCar ? target.eulerAngles.y : 0f;
            minimapCamera.transform.rotation = Quaternion.Euler(90f, yaw, 0f);   // look straight down
            minimapCamera.orthographicSize = viewRadius;
        }

        // Just before the minimap camera draws: semantic colors
        void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == minimapCamera && alwaysSemantic && colorizer) colorizer.SetMaterials(true);
        }

        // Right after: back to whatever the main view uses
        void OnEndCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == minimapCamera && alwaysSemantic && colorizer) colorizer.SetMaterials(colorizer.semanticView);
        }

        // Key N toggles the minimap (N is at the same place on AZERTY and QWERTY)
        static bool TogglePressed()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.N);
#elif ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame;
#else
            return false;
#endif
        }
    }
}