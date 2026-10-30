using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TCT.Gameplay
{
    ///  
    /// Единственное место, которое знает про Input System. Остальной код читает только это.
    /// Чтобы отключить управление (диалог, кат-сцена, смерть): inputReader.enabled = false.
    /// Пока компонент выключен, все действия отключены, и Move/JumpHeld/RunHeld возвращают «ничего не нажато».
    ///  
    public class PlayerInputReader : MonoBehaviour
    {
        // GameInput создаёт Unity из файла GameInput.inputactions.
        private GameInput input;

        ///  Срабатывает один раз в момент нажатия прыжка. 
        public event Action JumpPressed;

        public Vector2 Move => input.Movement.Move.ReadValue<Vector2>();
        public bool JumpHeld => input.Movement.Jump.IsPressed();
        public bool RunHeld => input.Movement.Run.IsPressed();

        private void Awake()
        {
            input = new GameInput();
        }

        private void OnEnable()
        {
            input.Enable();
            input.Movement.Jump.started += OnJumpStarted;
        }

        private void OnDisable()
        {
            // Отписываемся тем же методом, на который подписывались. С лямбдой так не получилось бы.
            input.Movement.Jump.started -= OnJumpStarted;
            input.Disable();
        }

        private void OnDestroy()
        {
            input.Dispose();
        }

        private void OnJumpStarted(InputAction.CallbackContext context)
        {
            JumpPressed?.Invoke();
        }
    }
}