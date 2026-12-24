using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Seamkeep.Player
{
    /// <summary>
    /// Zero-GC Input System reader binding directly to the existing InputSystem_Actions asset
    /// (Player/Move, Look, Jump, Sprint, Interact) with clean ESC / click cursor-lock toggling
    /// and a zero-cost VirtualInputOverride hook for autonomous PlayMode self-testing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamInputReader : MonoBehaviour
    {
        public struct VirtualInputState
        {
            public Vector2 Move;
            public Vector2 Look;
            public bool SprintHeld;
            public bool CrouchHeld;
            public bool JumpHeld;
            public bool JumpPressedThisFrame;
            public bool JumpReleasedThisFrame;
            public bool InteractPressedThisFrame;
        }

        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private CinemachineInputAxisController cameraInputController;
        [SerializeField] private bool lockCursorOnPlay = true;

        private InputActionMap _playerMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _interactAction;

        private bool _jumpPressedThisFrame;
        private bool _jumpReleasedThisFrame;
        private bool _crouchPressedThisFrame;
        private bool _interactPressedThisFrame;
        private bool _isCursorLocked;
        private bool _prevVirtualCrouchHeld;

        // Zero-cost virtual input override (inactive during normal play)
        private bool _useVirtualInput;
        private VirtualInputState _virtualState;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchHeld { get; private set; }
        public bool CrouchPressedThisFrame => _crouchPressedThisFrame;
        public bool JumpHeld { get; private set; }
        public bool JumpPressedThisFrame => _jumpPressedThisFrame;
        public bool JumpReleasedThisFrame => _jumpReleasedThisFrame;
        public bool InteractPressedThisFrame => _interactPressedThisFrame;
        public bool IsCursorLocked => _isCursorLocked;
        public bool IsVirtualInputActive => _useVirtualInput;
        public bool HasAnyGameplayInput =>
            MoveInput.sqrMagnitude > 0.01f
            || CrouchHeld
            || JumpHeld
            || _jumpPressedThisFrame
            || _interactPressedThisFrame;

        private void Awake()
        {
            BindActions();
        }

        private void OnEnable()
        {
            BindActions();
            if (_playerMap != null)
            {
                _playerMap.Enable();
            }

            if (!_useVirtualInput)
            {
                SetCursorLock(lockCursorOnPlay);
            }
        }

        private void OnDisable()
        {
            if (_playerMap != null)
            {
                _playerMap.Disable();
            }

            SetCursorLock(false);
        }

        private void Update()
        {
            if (_useVirtualInput)
            {
                MoveInput = _virtualState.Move;
                LookInput = _virtualState.Look;
                SprintHeld = _virtualState.SprintHeld;
                CrouchHeld = _virtualState.CrouchHeld;
                _crouchPressedThisFrame = _virtualState.CrouchHeld && !_prevVirtualCrouchHeld;
                _prevVirtualCrouchHeld = _virtualState.CrouchHeld;
                JumpHeld = _virtualState.JumpHeld;
                _jumpPressedThisFrame = _virtualState.JumpPressedThisFrame;
                _jumpReleasedThisFrame = _virtualState.JumpReleasedThisFrame;
                _interactPressedThisFrame = _virtualState.InteractPressedThisFrame;

                // Clear one-shot edge pulses after latching for this frame
                _virtualState.JumpPressedThisFrame = false;
                _virtualState.JumpReleasedThisFrame = false;
                _virtualState.InteractPressedThisFrame = false;
                return;
            }

            HandleCursorToggle();

            MoveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            LookInput = (_lookAction != null && _isCursorLocked) ? _lookAction.ReadValue<Vector2>() : Vector2.zero;

            SprintHeld = _sprintAction != null && _sprintAction.IsPressed();
            Keyboard kb = Keyboard.current;
            bool ctrlHeld = kb != null && kb.leftCtrlKey.isPressed;
            bool ctrlPressed = kb != null && kb.leftCtrlKey.wasPressedThisFrame;
            CrouchHeld = ctrlHeld || (_crouchAction != null && _crouchAction.IsPressed());
            _crouchPressedThisFrame = ctrlPressed || (_crouchAction != null && _crouchAction.WasPressedThisFrame());
            JumpHeld = _jumpAction != null && _jumpAction.IsPressed();
            _jumpPressedThisFrame = _jumpAction != null && _jumpAction.WasPressedThisFrame();
            _jumpReleasedThisFrame = _jumpAction != null && _jumpAction.WasReleasedThisFrame();
            _interactPressedThisFrame = _interactAction != null && _interactAction.WasPressedThisFrame();
        }

        public void ConsumeJumpPress()
        {
            _jumpPressedThisFrame = false;
        }

        public void SetVirtualInputEnabled(bool enabled)
        {
            _useVirtualInput = enabled;
            _virtualState = default;
            _prevVirtualCrouchHeld = false;
            if (enabled)
            {
                SetCursorLock(false);
            }
        }

        public void SetVirtualInput(in VirtualInputState state)
        {
            // Preserve any unconsumed one-shot jump press/release set earlier in the same tick
            bool pendingPress = _virtualState.JumpPressedThisFrame || state.JumpPressedThisFrame;
            bool pendingRelease = _virtualState.JumpReleasedThisFrame || state.JumpReleasedThisFrame;
            bool pendingInteract = _virtualState.InteractPressedThisFrame || state.InteractPressedThisFrame;
            _virtualState = state;
            _virtualState.JumpPressedThisFrame = pendingPress;
            _virtualState.JumpReleasedThisFrame = pendingRelease;
            _virtualState.InteractPressedThisFrame = pendingInteract;
        }

        public void SetCursorLock(bool locked)
        {
            _isCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;

            if (cameraInputController != null)
            {
                cameraInputController.enabled = locked && !_useVirtualInput;
            }
        }

        private void HandleCursorToggle()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetCursorLock(!_isCursorLocked);
                return;
            }

            if (!_isCursorLocked)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    SetCursorLock(true);
                }
            }
        }

        private void BindActions()
        {
            if (inputActions == null || _playerMap != null)
            {
                return;
            }

            _playerMap = inputActions.FindActionMap("Player", throwIfNotFound: false);
            if (_playerMap == null)
            {
                Debug.LogError("[SeamInputReader] ActionMap 'Player' not found in InputActionAsset.", this);
                return;
            }

            _moveAction = _playerMap.FindAction("Move", throwIfNotFound: false);
            _lookAction = _playerMap.FindAction("Look", throwIfNotFound: false);
            _jumpAction = _playerMap.FindAction("Jump", throwIfNotFound: false);
            _sprintAction = _playerMap.FindAction("Sprint", throwIfNotFound: false);
            _crouchAction = _playerMap.FindAction("Crouch", throwIfNotFound: false);
            _interactAction = _playerMap.FindAction("Interact", throwIfNotFound: false);
        }
    }
}
