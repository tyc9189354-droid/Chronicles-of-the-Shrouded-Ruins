using ShroudedRuins.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using EntityId = ShroudedRuins.Core.EntityId;

namespace ShroudedRuins.Engine
{
    /// <summary>
    /// Converts Unity New Input System actions into structured Engine/Core Intents.
    /// </summary>
    public sealed class InputIntentAdapter : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private CharacterMotor motor;
        [SerializeField] private ThirdPersonCameraRig cameraRig;
        [SerializeField] private CombatLoopController combatLoop;
        [SerializeField] private EntityActorTag actorTag;
        [SerializeField] private bool lockCursorOnStart = true;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _attackAction;

        private InputAction _dodgeAction;
        private InputAction _flyAction;
        private InputAction _lockOnAction;
        private InputAction _formationAction;
        private bool _attackStartedInGameplay;

        private void Awake()
        {
            if (actorTag == null) actorTag = GetComponent<EntityActorTag>();
            if (motor == null) motor = GetComponent<CharacterMotor>();

            if (inputActions != null)
            {
                var playerMap = inputActions.FindActionMap("Player", throwIfNotFound: false);
                if (playerMap != null)
                {
                    _moveAction = playerMap.FindAction("Move");
                    _lookAction = playerMap.FindAction("Look");
                    _jumpAction = playerMap.FindAction("Jump");
                    _sprintAction = playerMap.FindAction("Sprint");
                    _crouchAction = playerMap.FindAction("Crouch");
                    _attackAction = playerMap.FindAction("Attack");
                }
            }

            // Fallback / dedicated bindings for P1/P2 Dodge, Aerial Flight, Lock-On, and Formation
            _dodgeAction = new InputAction("Dodge", InputActionType.Button);
            _dodgeAction.AddBinding("<Mouse>/rightButton");
            _dodgeAction.AddBinding("<Keyboard>/leftAlt");
            _dodgeAction.AddBinding("<Gamepad>/buttonEast");

            _flyAction = new InputAction("ToggleFlight", InputActionType.Button);
            _flyAction.AddBinding("<Keyboard>/f");
            _flyAction.AddBinding("<Gamepad>/leftShoulder");

            _lockOnAction = new InputAction("LockOn", InputActionType.Button);
            _lockOnAction.AddBinding("<Mouse>/middleButton");
            _lockOnAction.AddBinding("<Keyboard>/tab");
            _lockOnAction.AddBinding("<Gamepad>/rightStickPress");

            _formationAction = new InputAction("PlaceFormation", InputActionType.Button);
            _formationAction.AddBinding("<Keyboard>/e");
            _formationAction.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable()
        {
            inputActions?.Enable();
            _dodgeAction.Enable();
            _flyAction.Enable();
            _lockOnAction.Enable();
            _formationAction.Enable();

            if (_jumpAction != null) _jumpAction.performed += OnJumpPerformed;
            if (_attackAction != null)
            {
                _attackAction.started += OnAttackStarted;
                _attackAction.canceled += OnAttackCanceled;
            }
            _dodgeAction.performed += OnDodgePerformed;
            _flyAction.performed += OnFlyPerformed;
            _lockOnAction.performed += OnLockOnPerformed;
            _formationAction.performed += OnFormationPerformed;

            if (lockCursorOnStart)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            if (_jumpAction != null) _jumpAction.performed -= OnJumpPerformed;
            if (_attackAction != null)
            {
                _attackAction.started -= OnAttackStarted;
                _attackAction.canceled -= OnAttackCanceled;
            }
            _dodgeAction.performed -= OnDodgePerformed;
            _flyAction.performed -= OnFlyPerformed;
            _lockOnAction.performed -= OnLockOnPerformed;
            _formationAction.performed -= OnFormationPerformed;

            _dodgeAction.Disable();
            _flyAction.Disable();
            _lockOnAction.Disable();
            _formationAction.Disable();
            inputActions?.Disable();
        }

        private void OnDestroy()
        {
            _dodgeAction?.Dispose();
            _flyAction?.Dispose();
            _lockOnAction?.Dispose();
            _formationAction?.Dispose();
        }

        private void Update()
        {
            // Allow Escape to toggle cursor lock for easy testing in Editor
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }

            Vector2 move = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector2 look = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
            bool sprint = _sprintAction != null && _sprintAction.IsPressed();
            bool ascend = _jumpAction != null && _jumpAction.IsPressed();
            bool descend = _crouchAction != null && _crouchAction.IsPressed();

            if (cameraRig != null && Cursor.lockState == CursorLockMode.Locked)
            {
                cameraRig.ApplyLookIntent(new LookIntent { LookDelta = look });
            }

            if (motor != null)
            {
                motor.SetMoveIntent(new MoveIntent
                {
                    MoveInput = move,
                    SprintHeld = sprint,
                    AscendHeld = ascend,
                    DescendHeld = descend
                });
            }
        }

        private void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            motor?.TriggerJump(new JumpIntent { ActorId = actorTag != null ? actorTag.Id : EntityId.Invalid });
        }

        private void OnDodgePerformed(InputAction.CallbackContext ctx)
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 move = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            var intent = new DodgeIntent
            {
                ActorId = actorTag != null ? actorTag.Id : EntityId.Invalid,
                MoveInput = move
            };
            if (combatLoop != null) combatLoop.OnPlayerDodgeRequested(intent);
            else motor?.TriggerDodge(intent);
        }

        private void OnAttackStarted(InputAction.CallbackContext ctx)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                _attackStartedInGameplay = false;
                return;
            }
            _attackStartedInGameplay = true;
            combatLoop?.OnPlayerAttackPressed();
        }

        private void OnAttackCanceled(InputAction.CallbackContext ctx)
        {
            if (!_attackStartedInGameplay) return;
            _attackStartedInGameplay = false;
            combatLoop?.OnPlayerAttackReleased();
        }

        private void OnFormationPerformed(InputAction.CallbackContext ctx)
        {
            combatLoop?.OnPlayerPlaceFormation();
        }

        private void OnFlyPerformed(InputAction.CallbackContext ctx)
        {
            motor?.ToggleFlight(new ToggleFlightIntent { ActorId = actorTag != null ? actorTag.Id : EntityId.Invalid });
        }

        private void OnLockOnPerformed(InputAction.CallbackContext ctx)
        {
            cameraRig?.ToggleLockOn();
        }
    }
}
