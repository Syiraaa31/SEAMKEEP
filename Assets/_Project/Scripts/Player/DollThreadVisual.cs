using UnityEngine;
using UnityEngine.Rendering;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Renders the active swing thread via LineRenderer in LateUpdate with a brief latch-whip curve
    /// that settles taut and casts no stray shadows.
    /// </summary>
    public sealed class DollThreadVisual : MonoBehaviour
    {
        [SerializeField] private DollSwingController swingController;
        [SerializeField] private Transform threadOrigin;
        [SerializeField] private LineRenderer lineRenderer;
        [Range(4, 24)] [SerializeField] private int segmentCount = 12;

        private void Awake()
        {
            if (swingController == null)
            {
                swingController = GetComponent<DollSwingController>();
            }

            if (lineRenderer == null && threadOrigin != null)
            {
                lineRenderer = threadOrigin.GetComponent<LineRenderer>();
            }

            if (lineRenderer == null)
            {
                lineRenderer = GetComponentInChildren<LineRenderer>(includeInactive: true);
            }

            ConfigureRenderer();
        }

        private void OnEnable()
        {
            ConfigureRenderer();
        }

        private void OnDisable()
        {
            if (lineRenderer != null)
            {
                lineRenderer.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (lineRenderer == null
                || swingController == null
                || !swingController.IsSwinging
                || swingController.ActiveAnchor == null)
            {
                if (lineRenderer != null && lineRenderer.enabled)
                {
                    lineRenderer.enabled = false;
                }

                return;
            }

            if (!lineRenderer.enabled)
            {
                lineRenderer.enabled = true;
            }

            int count = Mathf.Max(2, segmentCount);
            if (lineRenderer.positionCount != count)
            {
                lineRenderer.positionCount = count;
            }

            Vector3 start = threadOrigin != null
                ? threadOrigin.position
                : swingController.transform.position + Vector3.up * 0.95f;
            Vector3 end = swingController.ActiveAnchorPosition;

            DollSwingConfig cfg = swingController.Config;
            float settleDuration = cfg != null ? cfg.LatchSettleDuration : 0.14f;
            float initialAmp = cfg != null ? cfg.LatchInitialCurveAmplitude : 0.45f;
            float slackScale = cfg != null ? cfg.SlackSagScale : 0.35f;

            float tLatch = Mathf.Clamp01(swingController.SwingElapsedTime / Mathf.Max(0.01f, settleDuration));
            float decay = (1f - tLatch) * (1f - tLatch);
            float latchWave = initialAmp * decay * Mathf.Cos(tLatch * Mathf.PI * 1.5f);

            float actualDist = Vector3.Distance(start, end);
            float physicalSlack = Mathf.Max(0f, swingController.CurrentRopeLength - actualDist);
            float verticalSag = physicalSlack * slackScale + Mathf.Max(0f, latchWave);

            Vector3 ropeDir = actualDist > 0.001f ? (end - start) / actualDist : Vector3.up;
            Vector3 sideAxis = Vector3.Cross(ropeDir, Vector3.up);
            if (sideAxis.sqrMagnitude < 0.0001f)
            {
                sideAxis = Vector3.right;
            }
            else
            {
                sideAxis.Normalize();
            }

            float lateralWhip = initialAmp * 0.3f * decay * Mathf.Sin(tLatch * Mathf.PI * 2f);
            Vector3 controlPoint = Vector3.Lerp(start, end, 0.5f)
                - Vector3.up * verticalSag
                + sideAxis * lateralWhip;

            float invSegments = 1f / (count - 1);
            for (int i = 0; i < count; i++)
            {
                float u = i * invSegments;
                float oneMinusU = 1f - u;
                Vector3 pos = (oneMinusU * oneMinusU) * start
                    + (2f * oneMinusU * u) * controlPoint
                    + (u * u) * end;
                lineRenderer.SetPosition(i, pos);
            }
        }

        private void ConfigureRenderer()
        {
            if (lineRenderer == null)
            {
                return;
            }

            lineRenderer.useWorldSpace = true;
            lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.enabled = false;
        }
    }
}
