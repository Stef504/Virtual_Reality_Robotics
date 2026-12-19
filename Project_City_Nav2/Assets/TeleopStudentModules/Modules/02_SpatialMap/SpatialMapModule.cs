using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TeleopStudentModules
{
    // STUDENT 2 owns this file and its generated panel/prefab.
    // Map is a top-down CAMERA VIEW initially. It is NOT SLAM or occupancy mapping.
    public sealed class SpatialMapModule : MonoBehaviour
    {
        public TeleopStudentContext context;
        public RawImage mapImage;
        public RectTransform marker;
        public Text coordinateText, statusText, scenarioText; // Added scenarioText UI element
        public Button zoomInButton, zoomOutButton, resetZoomButton;
        
        [Header("Scenario Control UI")]
        [Tooltip("For user to select active scenarios directly from the UI.")]
        public Dropdown scenarioDropdown;
        public Button nextScenarioButton;
        public Button prevScenarioButton;
        [Range(1f, 3f)] public float zoom = 1f;

        private ScenarioContainerManager scenarioManager;

        void Start()
        {
            if (zoomInButton) zoomInButton.onClick.AddListener(() => zoom = Mathf.Clamp(zoom + 0.25f, 1f, 3f));
            if (zoomOutButton) zoomOutButton.onClick.AddListener(() => zoom = Mathf.Clamp(zoom - 0.25f, 1f, 3f));
            if (resetZoomButton) resetZoomButton.onClick.AddListener(() => zoom = 1f);
        
            // Locate the Scenario Container Manager in the scene
            scenarioManager = FindObjectOfType<ScenarioContainerManager>();
            SetupScenarioUI();
        }

        private void SetupScenarioUI()
        {
            if (scenarioManager == null) return;

            // Populate Dropdown options dynamically from registered scenario objects
            if (scenarioDropdown != null)
            {
                scenarioDropdown.ClearOptions();
                List<string> options = new List<string>();
                for (int i = 0; i < scenarioManager.scenarios.Count; i++)
                {
                    if (scenarioManager.scenarios[i] != null)
                        options.Add(scenarioManager.scenarios[i].name);
                    else
                        options.Add($"Scenario {i + 1}");
                }
                scenarioDropdown.AddOptions(options);

                // Set initial active dropdown item
                scenarioDropdown.value = scenarioManager.CurrentScenarioIndex;
                scenarioDropdown.onValueChanged.AddListener(OnScenarioDropdownChanged);
            }

            if (nextScenarioButton != null)
                nextScenarioButton.onClick.AddListener(OnNextScenarioClicked);

            if (prevScenarioButton != null)
                prevScenarioButton.onClick.AddListener(OnPrevScenarioClicked);
        }

        private void OnScenarioDropdownChanged(int index)
        {
            if (scenarioManager != null)
            {
                scenarioManager.ActivateScenario(index);
            }
        }

        private void OnNextScenarioClicked()
        {
            if (scenarioManager != null)
            {
                scenarioManager.NextScenario();
                if (scenarioDropdown != null)
                    scenarioDropdown.SetValueWithoutNotify(scenarioManager.CurrentScenarioIndex);
            }
        }

        private void OnPrevScenarioClicked()
        {
            if (scenarioManager != null)
            {
                scenarioManager.PreviousScenario();
                if (scenarioDropdown != null)
                    scenarioDropdown.SetValueWithoutNotify(scenarioManager.CurrentScenarioIndex);
            }
        }

        void LateUpdate()
        {
            if (!context) context = FindObjectOfType<TeleopStudentContext>();
            if (!context) return;

            TeleopFrame frame = context.Current;

            // 1. Top-down map image rendering & zoom UV calculation
            if (mapImage)
            {
                mapImage.texture = frame.mapImage;
                mapImage.color = frame.mapImage ? Color.white : Color.black;
                float span = 1f / Mathf.Max(1f, zoom);
                mapImage.uvRect = new Rect((1f - span) * 0.5f, (1f - span) * 0.5f, span, span);
            }

            // 2. Robot / Scenario Marker positioning & rotation
            if (marker)
            {
                bool visible = frame.mapImage && frame.mapMarkerAvailable;
                marker.gameObject.SetActive(visible);
                if (visible)
                {
                    float span = 1f / Mathf.Max(1f, zoom);
                    Vector2 uv = (frame.mapMarkerUV - new Vector2((1f - span) * 0.5f, (1f - span) * 0.5f)) / span;
                    marker.anchorMin = marker.anchorMax = uv;
                    marker.anchoredPosition = Vector2.zero;
                    marker.localRotation = Quaternion.Euler(0, 0, frame.mapMarkerDegrees);
                    marker.gameObject.SetActive(uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f);
                }
            }

            // 3. Robot pose coordinates
            if (coordinateText)
            {
                coordinateText.text = frame.poseAvailable
                    ? string.Format("ROBOT  X {0:F1} m   Z {1:F1} m    YAW {2:F0}°", frame.robotWorldPosition.x, frame.robotWorldPosition.z, frame.robotYawDegrees)
                    : "ROBOT POSE UNAVAILABLE";
            }

            // 4. Status text
            if (statusText)
            {
                statusText.text = frame.mapImage == null ? "NO MAP — assign top-down RenderTexture" :
                    (frame.mapMarkerAvailable ? "TOP-DOWN REFERENCE — NOT SLAM" : "MAP IMAGE — MARKER NOT CALIBRATED");
            }

            // 5. Active Scenario Label (On Top Border) & Sync Dropdown State
            if (scenarioManager != null)
            {
                if (scenarioText)
                {
                    scenarioText.text = $"ACTIVE SCENARIO: {scenarioManager.ActiveScenarioName}";
                }

                if (scenarioDropdown != null && scenarioDropdown.value != scenarioManager.CurrentScenarioIndex)
                {
                    scenarioDropdown.SetValueWithoutNotify(scenarioManager.CurrentScenarioIndex);
                }
            }
        }
    }
}