using UnityEngine;
using UnityEngine.InputSystem;

namespace MonsterFarm.Player
{
    // Abstraction so PlayerController never needs to change when touch controls
    // (a virtual joystick) are added later -- just implement this and call SetInputProvider.
    public interface IMoveInput
    {
        Vector2 GetMoveInput();
    }

    public class KeyboardInputProvider : IMoveInput
    {
        public Vector2 GetMoveInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            float x = 0f, y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y);
        }
    }
}
