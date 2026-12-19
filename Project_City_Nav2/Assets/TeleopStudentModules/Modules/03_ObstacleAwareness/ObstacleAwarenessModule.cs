
using UnityEngine;
using UnityEngine.UI;

namespace TeleopStudentModules
{
    // STUDENT 3 owns this file and its generated panel/prefab.
    // Local scene raycasts are NOT a physical LiDAR.
    // Vibration is NOT implemented.
    public sealed class ObstacleAwarenessModule : MonoBehaviour
    {
        // Original shared data
        public TeleopStudentContext context;

        // Original left/right UI
        public Text leftText, rightText, statusText, thresholdText;
        public Image leftBar, rightBar;
        public Button increaseWarningButton, decreaseWarningButton;

        [Header("Reference: AIM paper proximity thresholds (meters)")]
        [Min(0.1f)] public float warningDistance = 0.85f;
        [Min(0.05f)] public float stopDistance = 0.50f;

        // NEW: Reference to pedestrian detector
        [Header("Pedestrian Detection")]
        public PedestrianDetector pedestrianDetector;

        // NEW: Front pedestrian UI
        [Header("Front Pedestrian UI")]
        public Text frontText;
        public Text pedestrianCountText;
        public Text pedestrianStatusText;
        public Image frontBar;

        void Start()
        {
            // Original warning buttons
            if (increaseWarningButton)
                increaseWarningButton.onClick.AddListener(() =>
                    warningDistance = Mathf.Min(3f, warningDistance + 0.1f));

            if (decreaseWarningButton)
                decreaseWarningButton.onClick.AddListener(() =>
                    warningDistance = Mathf.Max(
                        stopDistance + 0.05f,
                        warningDistance - 0.1f));
        }

        // Original urgency calculation
        public float Urgency(float distance)
        {
            return Mathf.Clamp01(
                (warningDistance - distance) /
                Mathf.Max(0.01f, warningDistance - stopDistance));
        }

        // Original proximity bar visualization
        void SetBar(Image bar, float urgency)
        {
            if (!bar) return;

            RectTransform rect = bar.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(Mathf.Clamp01(urgency), 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            bar.color = urgency >= 0.75f
                ? new Color(.96f, .26f, .25f)
                : new Color(1f, .70f, .28f);
        }

        void LateUpdate()
        {
            // ORIGINAL: Left/right proximity UI
            if (!context)
                context = FindObjectOfType<TeleopStudentContext>();

            if (context)
            {
                TeleopFrame frame = context.Current;

                if (thresholdText)
                    thresholdText.text =
                        "WARN " + warningDistance.ToString("F2") + " m";

                if (!frame.proximityAvailable)
                {
                    if (leftText) leftText.text = "LEFT N/A";
                    if (rightText) rightText.text = "RIGHT N/A";
                    if (statusText)
                        statusText.text = "NO PROXIMITY INPUT";

                    SetBar(leftBar, 0f);
                    SetBar(rightBar, 0f);
                }
                else
                {
                    float l = Urgency(frame.leftDistanceMeters);
                    float r = Urgency(frame.rightDistanceMeters);

                    if (leftText)
                        leftText.text = "LEFT " +
                            frame.leftDistanceMeters.ToString("F2") + " m";

                    if (rightText)
                        rightText.text = "RIGHT " +
                            frame.rightDistanceMeters.ToString("F2") + " m";

                    SetBar(leftBar, l);
                    SetBar(rightBar, r);

                    if (statusText)
                    {
                        statusText.text =
                            (l >= 1f || r >= 1f)
                            ? "CRITICAL PROXIMITY"
                            : ((l > 0f || r > 0f)
                                ? "OBSTACLE NEAR - VISUAL PREVIEW"
                                : "CLEAR WITHIN WARNING RANGE");
                    }
                }
            }

            // NEW: Update front pedestrian information
            UpdatePedestrianUI();
        }

        // NEW: Connect detection results to the UI
        void UpdatePedestrianUI()
        {
            if (!pedestrianDetector)
            {
                if (frontText)
                    frontText.text = "FRONT N/A";

                if (pedestrianCountText)
                    pedestrianCountText.text = "PEDESTRIANS N/A";

                if (pedestrianStatusText)
                    pedestrianStatusText.text = "DETECTOR NOT CONNECTED";

                SetBar(frontBar, 0f);
                return;
            }

            int count = pedestrianDetector.pedestrianCount;

            if (pedestrianCountText)
                pedestrianCountText.text =
                    "PEDESTRIANS DETECTED: " + count;

            if (pedestrianDetector.corridorPedestrianCount == 0)
            {
                if (frontText)
                    frontText.text = "FRONT: NO PEDESTRIAN";

                if (pedestrianStatusText)
                    pedestrianStatusText.text = "PEDESTRIAN: CLEAR";

                SetBar(frontBar, 0f);
                return;
            }

            float distance =
                pedestrianDetector.nearestPedestrianDistance;

            if (frontText)
                frontText.text =
                    "FRONT: " + distance.ToString("F2") + " m";

            if (pedestrianStatusText)
                pedestrianStatusText.text =
                    "PEDESTRIAN: " +
                    pedestrianDetector.currentSafetyStatus.ToString();

            // Front bar uses pedestrian safety thresholds
            float warn = Mathf.Max(
                pedestrianDetector.warningDistance,
                pedestrianDetector.stopDistance + 0.01f);

            float stop = pedestrianDetector.stopDistance;

            float urgency = Mathf.Clamp01(
                (warn - distance) /
                Mathf.Max(0.01f, warn - stop));

            SetBar(frontBar, urgency);
        }
    }
}
