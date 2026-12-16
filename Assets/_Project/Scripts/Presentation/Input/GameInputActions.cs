using System;
using UnityEngine.InputSystem;

namespace Game.Presentation.Input
{
    /// <summary>
    /// Battle input actions, built in code with their default bindings.
    /// They are plain InputActions, so the settings menu (M7) can rebind them and save the overrides as JSON.
    /// </summary>
    public sealed class GameInputActions : IDisposable
    {
        public GameInputActions()
        {
            Pan = new InputAction("Pan", InputActionType.Value, expectedControlType: "Vector2");
            Pan.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            Pan.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            Rotate = new InputAction("Rotate", InputActionType.Value, expectedControlType: "Axis");
            Rotate.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/q")
                .With("Positive", "<Keyboard>/e");

            Zoom = new InputAction("Zoom", InputActionType.PassThrough, "<Mouse>/scroll/y", expectedControlType: "Axis");
            DragPan = new InputAction("DragPan", InputActionType.Button, "<Mouse>/middleButton");
            PointerDelta = new InputAction("PointerDelta", InputActionType.PassThrough, "<Pointer>/delta", expectedControlType: "Vector2");
            PointerPosition = new InputAction("PointerPosition", InputActionType.PassThrough, "<Pointer>/position", expectedControlType: "Vector2");

            Confirm = new InputAction("Confirm", InputActionType.Button, "<Mouse>/leftButton");
            Cancel = new InputAction("Cancel", InputActionType.Button, "<Mouse>/rightButton");
            Cancel.AddBinding("<Keyboard>/escape");
            Pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/space");
            Restart = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
            Ability1 = new InputAction("Ability1", InputActionType.Button, "<Keyboard>/1");
            Ability1.AddBinding("<Keyboard>/numpad1");
            Ability2 = new InputAction("Ability2", InputActionType.Button, "<Keyboard>/2");
            Ability2.AddBinding("<Keyboard>/numpad2");
        }

        /// <summary>WASD / arrow keys: camera pan.</summary>
        public InputAction Pan { get; }

        /// <summary>Q / E: camera rotation.</summary>
        public InputAction Rotate { get; }

        /// <summary>Mouse wheel: zoom.</summary>
        public InputAction Zoom { get; }

        /// <summary>Middle mouse button held: drag to pan.</summary>
        public InputAction DragPan { get; }

        public InputAction PointerDelta { get; }

        public InputAction PointerPosition { get; }

        /// <summary>Left click: place / select / drag to merge.</summary>
        public InputAction Confirm { get; }

        /// <summary>Right click or Esc: card to the reserve / clear selection.</summary>
        public InputAction Cancel { get; }

        /// <summary>Space: pause / resume.</summary>
        public InputAction Pause { get; }

        /// <summary>R: restart the battle (prototype helper).</summary>
        public InputAction Restart { get; }

        /// <summary>1: first ability of the deck.</summary>
        public InputAction Ability1 { get; }

        /// <summary>2: second ability of the deck.</summary>
        public InputAction Ability2 { get; }

        public void Enable()
        {
            foreach (var action in All())
            {
                action.Enable();
            }
        }

        public void Disable()
        {
            foreach (var action in All())
            {
                action.Disable();
            }
        }

        public void Dispose()
        {
            foreach (var action in All())
            {
                action.Dispose();
            }
        }

        private InputAction[] All()
        {
            return new[] { Pan, Rotate, Zoom, DragPan, PointerDelta, PointerPosition, Confirm, Cancel, Pause, Restart, Ability1, Ability2 };
        }
    }
}
