using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Reads player locomotion inputs from InputSystem_Actions without disabling shared actions
    /// (such as Player/Look used by CinemachineInputAxisController), and gates Cinemachine look
    /// input behind Game View cursor lock state.
    /// </summary>
    public sealed class DollInputReader : MonoBehaviour
    {
        private const string ActionMapName = "Player";
        private const string MoveActionName = "Move";
        private const string JumpActionName = "Jump";
        private const string SprintActionName = "Sprint";
        private const string CrouchActionName = "Crouch";
        private const string InteractActionName = "Interact";

        [Header("Input Asset")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Crouch Mode")]
        [Tooltip("When true, pressing Crouch toggles crouch state. When false, Crouch must be held.")]
        [SerializeField] private bool crouchToggle = true;

        [Header("Cursor Lock & Camera Look Gate")]
        [SerializeField] private CinemachineInputAxisController cameraInputController;
        [SerializeField] private bool lockCursorOnPlay = true;
        [Tooltip("Mouse look sensitivity in degrees per pixel while cursor is locked.")]
        [Min(0.01f)] [SerializeField] private float mouseLookSensitivity = 0.15f;
        [Tooltip("Gamepad right-stick look speed in degrees per second while cursor is locked.")]
        [Min(1f)] [SerializeField] private float gamepadLookSpeed = 140f;

        private InputAction m_MoveAction;
        private InputAction m_JumpAction;
        private InputAction m_SprintAction;
        private InputAction m_CrouchAction;
        private InputAction m_InteractAction;
        private InputAction m_SwingAction;

        public Vector2 MoveInput => m_MoveAction != null ? m_MoveAction.ReadValue<Vector2>() : Vector2.zero;
        public bool IsSprintHeld { get; private set; }
        public bool IsCrouchHeld { get; private set; }
        public bool IsInteractHeld => m_InteractAction != null && m_InteractAction.IsPressed();
        public bool IsSwingHeld { get; private set; }
        public bool CrouchToggle => crouchToggle;
        public bool IsCursorLocked => Cursor.lockState == CursorLockMode.Locked;

        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action CrouchToggled;
        public event Action SprintPressed;
        public event Action InteractPressed;
        public event Action InteractHeld;
        public event Action InteractReleased;
        public event Action SwingPressed;
        public event Action SwingReleased;

        private void OnEnable()
        {
            BindPlayerActions();
            BindSwingAction();
            BindCameraLookGate();
        }

        private void Start()
        {
            if (lockCursorOnPlay && Application.isFocused)
            {
                SetCursorLocked(true);
            }
        }

        private void Update()
        {
            // Keep cursor visibility synced if the Editor's own Esc shortcut unlocked the cursor.
            if (!IsCursorLocked)
            {
                if (!Cursor.visible)
                {
                    Cursor.visible = true;
                }

                if (IsSwingHeld)
                {
                    IsSwingHeld = false;
                    SwingReleased?.Invoke();
                }
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
                return;
            }

            if (!IsCursorLocked
                && Application.isFocused
                && Mouse.current != null
                && Mouse.current.leftButton.wasPressedThisFrame
                && IsPointerInsideGameView())
            {
                SetCursorLocked(true);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                SetCursorLocked(false);
            }
        }

        private void OnDisable()
        {
            UnbindPlayerActions();
            UnbindSwingAction();
            UnbindCameraLookGate();

            IsSprintHeld = false;
            IsCrouchHeld = false;
            IsSwingHeld = false;
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            if (m_SwingAction != null)
            {
                m_SwingAction.Dispose();
                m_SwingAction = null;
            }
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;

            if (!locked && IsSwingHeld)
            {
                IsSwingHeld = false;
                SwingReleased?.Invoke();
            }
        }

        private void BindPlayerActions()
        {
            if (inputActions == null)
            {
                Debug.LogWarning($"{nameof(DollInputReader)} on '{name}' has no InputActionAsset assigned.", this);
                return;
            }

            InputActionMap playerMap = inputActions.FindActionMap(ActionMapName, throwIfNotFound: false);
            if (playerMap == null)
            {
                Debug.LogError($"{nameof(DollInputReader)}: Action map '{ActionMapName}' not found in '{inputActions.name}'.", this);
                return;
            }

            m_MoveAction = playerMap.FindAction(MoveActionName, throwIfNotFound: false);
            m_JumpAction = playerMap.FindAction(JumpActionName, throwIfNotFound: false);
            m_SprintAction = playerMap.FindAction(SprintActionName, throwIfNotFound: false);
            m_CrouchAction = playerMap.FindAction(CrouchActionName, throwIfNotFound: false);
            m_InteractAction = playerMap.FindAction(InteractActionName, throwIfNotFound: false);

            // Enable only the locomotion actions this component owns; never disable the map or Player/Look.
            m_MoveAction?.Enable();

            if (m_JumpAction != null)
            {
                m_JumpAction.performed += HandleJumpPerformed;
                m_JumpAction.canceled += HandleJumpCanceled;
                m_JumpAction.Enable();
            }

            if (m_SprintAction != null)
            {
                m_SprintAction.performed += HandleSprintPerformed;
                m_SprintAction.canceled += HandleSprintCanceled;
                m_SprintAction.Enable();
            }

            if (m_CrouchAction != null)
            {
                m_CrouchAction.performed += HandleCrouchPerformed;
                m_CrouchAction.canceled += HandleCrouchCanceled;
                m_CrouchAction.Enable();
            }

            if (m_InteractAction != null)
            {
                // Player/Interact has a Hold interaction in InputSystem_Actions:
                // started fires immediately on press (clean tap), performed fires when Hold completes.
                m_InteractAction.started += HandleInteractStarted;
                m_InteractAction.performed += HandleInteractPerformed;
                m_InteractAction.canceled += HandleInteractCanceled;
                m_InteractAction.Enable();
            }
        }

        private void UnbindPlayerActions()
        {
            m_MoveAction?.Disable();

            if (m_JumpAction != null)
            {
                m_JumpAction.performed -= HandleJumpPerformed;
                m_JumpAction.canceled -= HandleJumpCanceled;
                m_JumpAction.Disable();
            }

            if (m_SprintAction != null)
            {
                m_SprintAction.performed -= HandleSprintPerformed;
                m_SprintAction.canceled -= HandleSprintCanceled;
                m_SprintAction.Disable();
            }

            if (m_CrouchAction != null)
            {
                m_CrouchAction.performed -= HandleCrouchPerformed;
                m_CrouchAction.canceled -= HandleCrouchCanceled;
                m_CrouchAction.Disable();
            }

            if (m_InteractAction != null)
            {
                m_InteractAction.started -= HandleInteractStarted;
                m_InteractAction.performed -= HandleInteractPerformed;
                m_InteractAction.canceled -= HandleInteractCanceled;
                m_InteractAction.Disable();
            }

            m_MoveAction = null;
            m_JumpAction = null;
            m_SprintAction = null;
            m_CrouchAction = null;
            m_InteractAction = null;
        }

        private void BindSwingAction()
        {
            if (m_SwingAction == null)
            {
                m_SwingAction = new InputAction("Swing", InputActionType.Button);
                m_SwingAction.AddBinding("<Mouse>/rightButton");
                m_SwingAction.AddBinding("<Gamepad>/rightTrigger");
            }

            m_SwingAction.performed += HandleSwingPerformed;
            m_SwingAction.canceled += HandleSwingCanceled;
            m_SwingAction.Enable();
        }

        private void UnbindSwingAction()
        {
            if (m_SwingAction != null)
            {
                m_SwingAction.performed -= HandleSwingPerformed;
                m_SwingAction.canceled -= HandleSwingCanceled;
                m_SwingAction.Disable();
            }
        }

        private void BindCameraLookGate()
        {
            if (cameraInputController == null)
            {
                cameraInputController = FindFirstObjectByType<CinemachineInputAxisController>();
            }

            if (cameraInputController != null)
            {
                cameraInputController.ReadControlValueOverride = ReadGatedLookInput;
            }
        }

        private void UnbindCameraLookGate()
        {
            if (cameraInputController != null
                && cameraInputController.ReadControlValueOverride == ReadGatedLookInput)
            {
                cameraInputController.ReadControlValueOverride = null;
            }
        }

        private float ReadGatedLookInput(
            InputAction action,
            IInputAxisOwner.AxisDescriptor.Hints hint,
            UnityEngine.Object context,
            CinemachineInputAxisController.Reader.ControlValueReader defaultReader)
        {
            if (!IsCursorLocked || defaultReader == null)
            {
                return 0f;
            }

            float raw = defaultReader(action, hint, context, null);
            if (Mathf.Approximately(raw, 0f))
            {
                return 0f;
            }

            // Player/Look in InputSystem_Actions has no processors:
            // - Pointer delta is pixels/frame, so divide by active deltaTime so Cinemachine's * deltaTime yields degrees/pixel.
            // - Stick/gamepad values are [-1, 1], so scale to degrees/second.
            if (action.activeControl?.device is Pointer)
            {
                float dt = context is CinemachineInputAxisController controller && controller.IgnoreTimeScale
                    ? Time.unscaledDeltaTime
                    : Time.deltaTime;
                return dt > 0f ? (raw * mouseLookSensitivity) / dt : 0f;
            }

            return raw * gamepadLookSpeed;
        }

        private void HandleJumpPerformed(InputAction.CallbackContext _)
        {
            JumpPressed?.Invoke();
        }

        private void HandleJumpCanceled(InputAction.CallbackContext _)
        {
            JumpReleased?.Invoke();
        }

        private void HandleSprintPerformed(InputAction.CallbackContext _)
        {
            IsSprintHeld = true;
            SprintPressed?.Invoke();
        }

        private void HandleSprintCanceled(InputAction.CallbackContext _)
        {
            IsSprintHeld = false;
        }

        private void HandleCrouchPerformed(InputAction.CallbackContext _)
        {
            IsCrouchHeld = true;
            if (crouchToggle)
            {
                CrouchToggled?.Invoke();
            }
        }

        private void HandleCrouchCanceled(InputAction.CallbackContext _)
        {
            IsCrouchHeld = false;
        }

        private void HandleInteractStarted(InputAction.CallbackContext _)
        {
            InteractPressed?.Invoke();
        }

        private void HandleInteractPerformed(InputAction.CallbackContext _)
        {
            InteractHeld?.Invoke();
        }

        private void HandleInteractCanceled(InputAction.CallbackContext _)
        {
            InteractReleased?.Invoke();
        }

        private void HandleSwingPerformed(InputAction.CallbackContext _)
        {
            if (!IsCursorLocked)
            {
                return;
            }

            IsSwingHeld = true;
            SwingPressed?.Invoke();
        }

        private void HandleSwingCanceled(InputAction.CallbackContext _)
        {
            if (!IsSwingHeld)
            {
                return;
            }

            IsSwingHeld = false;
            SwingReleased?.Invoke();
        }

        private static bool IsPointerInsideGameView()
        {
            if (Mouse.current == null)
            {
                return false;
            }

            Vector2 pos = Mouse.current.position.ReadValue();
            return pos.x >= 0f && pos.x <= Screen.width
                && pos.y >= 0f && pos.y <= Screen.height;
        }
    }
}
