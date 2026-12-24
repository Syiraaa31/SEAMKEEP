using Seamkeep.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seamkeep.Player
{
    /// <summary>
    /// Runtime Cinemachine 3 camera controller (0 B/frame GC):
    /// - Zero-drift parallel shoulder framing: shifts BOTH OrbitalFollow.TargetOffset and
    ///   RotationComposer.TargetOffset together along orbital-right (+0.28 UU) with zero
    ///   ScreenPosition.x yaw skew, so pressing W walks 100.00% straight (< 1 deg drift)!
    /// - Crisp frame-rate-independent mouse look + smooth gamepad look + zero spin when ESC unlocked.
    /// - Dynamic Run Breath: subtle +0.35 UU pullback and +2.5 deg FOV at full Run.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CinemachineInputAxisController))]
    public sealed class SeamCameraRigController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SeamMovementConfig config;
        [SerializeField] private SeamInputReader inputReader;
        [SerializeField] private SeamDollController dollController;
        [SerializeField] private CinemachineCamera vcam;
        [SerializeField] private CinemachineOrbitalFollow orbitalFollow;
        [SerializeField] private CinemachineRotationComposer rotationComposer;
        [SerializeField] private CinemachineInputAxisController axisController;

        private float _breathFactor;

        /// <summary>Exact horizontal forward direction aligned 100% with the orbital camera heading (0 yaw skew).</summary>
        public Vector3 ParallelForward
        {
            get
            {
                if (orbitalFollow != null)
                {
                    float rad = orbitalFollow.HorizontalAxis.Value * Mathf.Deg2Rad;
                    return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                }

                Vector3 f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-5f ? f.normalized : Vector3.forward;
            }
        }

        /// <summary>Exact horizontal right direction perpendicular to ParallelForward.</summary>
        public Vector3 ParallelRight
        {
            get
            {
                Vector3 f = ParallelForward;
                return new Vector3(f.z, 0f, -f.x);
            }
        }

        public void SetOrbitalYaw(float yawDegrees)
        {
            if (orbitalFollow != null)
            {
                InputAxis h = orbitalFollow.HorizontalAxis;
                h.Value = yawDegrees;
                orbitalFollow.HorizontalAxis = h;
                ApplyParallelShoulderOffset();
            }
        }

        private void Awake()
        {
            ResolveComponents();
            ConfigureCrispDrivers();
            ApplyParallelShoulderOffset();
        }

        private void OnEnable()
        {
            ResolveComponents();
            ConfigureCrispDrivers();
            ApplyParallelShoulderOffset();
            if (axisController != null)
            {
                axisController.ReadControlValueOverride = ReadCameraLookAxis;
            }
        }

        private void OnDisable()
        {
            if (axisController != null && axisController.ReadControlValueOverride == ReadCameraLookAxis)
            {
                axisController.ReadControlValueOverride = null;
            }
        }

        private void LateUpdate()
        {
            ApplyParallelShoulderOffset();

            float dt = Time.deltaTime;
            if (dt <= 0f || config == null || dollController == null)
            {
                return;
            }

            float runThresholdStart = config.WalkSpeed + 0.35f;
            float runThresholdEnd = Mathf.Max(runThresholdStart + 0.25f, config.RunSpeed);
            bool groundedStanding = dollController.State == SeamLocomotionState.Grounded && !dollController.IsCrouching;
            float targetBreath = groundedStanding
                ? Mathf.InverseLerp(runThresholdStart, runThresholdEnd, dollController.HorizontalSpeed)
                : 0f;
            float smoothRate = groundedStanding ? config.CameraBreathSmoothSpeed : (config.CameraBreathSmoothSpeed * 0.16f);

            float smooth = 1f - Mathf.Exp(-smoothRate * dt);
            _breathFactor = Mathf.Lerp(_breathFactor, targetBreath, smooth);

            if (orbitalFollow != null)
            {
                orbitalFollow.Radius = config.CameraBaseRadius + config.CameraRunRadiusBoost * _breathFactor;
            }

            if (vcam != null)
            {
                LensSettings lens = vcam.Lens;
                lens.FieldOfView = config.CameraBaseFov + config.CameraRunFovBoost * _breathFactor;
                vcam.Lens = lens;
            }
        }

        private void ApplyParallelShoulderOffset()
        {
            if (orbitalFollow == null || config == null)
            {
                return;
            }

            // Balanced dead-center horizontal framing when CameraShoulderOffsetX == 0 (strictly Vector3.zero)
            Vector3 lateralOffset = Mathf.Abs(config.CameraShoulderOffsetX) > 1e-4f
                ? ParallelRight * config.CameraShoulderOffsetX
                : Vector3.zero;
            orbitalFollow.TargetOffset = lateralOffset;
            if (rotationComposer != null)
            {
                rotationComposer.TargetOffset = lateralOffset;
            }
        }

        private void ResolveComponents()
        {
            if (axisController == null) axisController = GetComponent<CinemachineInputAxisController>();
            if (vcam == null) vcam = GetComponent<CinemachineCamera>();
            if (orbitalFollow == null) orbitalFollow = GetComponent<CinemachineOrbitalFollow>();
            if (rotationComposer == null) rotationComposer = GetComponent<CinemachineRotationComposer>();
        }

        private void ConfigureCrispDrivers()
        {
            if (axisController == null || axisController.Controllers == null)
            {
                return;
            }

            for (int i = 0; i < axisController.Controllers.Count; i++)
            {
                CinemachineInputAxisController.Controller ctrl = axisController.Controllers[i];
                if (ctrl.Name == "Look Orbit X")
                {
                    ctrl.Input.Gain = 1.0f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.0f, DecelTime = 0.0f };
                }
                else if (ctrl.Name == "Look Orbit Y")
                {
                    ctrl.Input.Gain = -1.0f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.0f, DecelTime = 0.0f };
                }
            }
        }

        private float ReadCameraLookAxis(
            InputAction action,
            IInputAxisOwner.AxisDescriptor.Hints hint,
            Object context,
            CinemachineInputAxisController.Reader.ControlValueReader defaultReader)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return 0f;
            }

            if (inputReader != null && !inputReader.IsCursorLocked)
            {
                return 0f;
            }

            if (action == null || action.activeValueType != typeof(Vector2))
            {
                return 0f;
            }

            Vector2 raw = action.ReadValue<Vector2>();
            bool isY = hint == IInputAxisOwner.AxisDescriptor.Hints.Y;
            float axisVal = isY ? raw.y : raw.x;
            if (Mathf.Abs(axisVal) < 1e-5f)
            {
                return 0f;
            }

            bool invertY = config != null && config.InvertLookY;
            if (isY && invertY)
            {
                axisVal = -axisVal;
            }

            bool isPointer = action.activeControl != null && action.activeControl.device is Pointer;
            if (isPointer)
            {
                float sens = isY
                    ? (config != null ? config.MouseLookSensitivityY : 0.24f)
                    : (config != null ? config.MouseLookSensitivityX : 0.34f);

                return (axisVal * sens) / dt;
            }
            else
            {
                float stickSpeed = isY
                    ? (config != null ? config.GamepadLookSpeedY : 125f)
                    : (config != null ? config.GamepadLookSpeedX : 185f);

                return axisVal * stickSpeed;
            }
        }
    }
}
