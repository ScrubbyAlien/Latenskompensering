using System;
using UnityEngine;
using XInputDotNetPure;

public class XInputGamePadManager
{
    public event Action OnAPressed;
    public event Action OnXPressed;

    private PlayerIndex playerIndex;

    public Vector2 leftStickInput { get; private set; }
    public bool aPressedSinceLastUpdate { get; private set; }
    public bool aReleasedSinceLastUpdate { get; private set; }
    public bool xPressedSinceLastUpdate { get; private set; }
    public bool xReleasedSinceLastUpdate { get; private set; }

    private bool _aIsPressed;
    public bool aIsPressed {
        get => _aIsPressed;
        private set {
            if (value && !_aIsPressed) { // pressed but wasnt pressed last update
                aPressedSinceLastUpdate = true;
                OnAPressed?.Invoke();
            }
            else if (value && _aIsPressed) { // presed and was pressed last update
                aPressedSinceLastUpdate = false;
            }
            else if (!value && _aIsPressed) { // not pressed and was pressed last update
                aReleasedSinceLastUpdate = true;
            }
            else if (!value && !_aIsPressed) { // not pressed and wasnt pressed last update
                aReleasedSinceLastUpdate = false;
            }
            _aIsPressed = value;
        }
    }

    private bool _xIsPressed;
    public bool xIsPressed {
        get => _xIsPressed;
        private set {
            if (value && !_xIsPressed) { // pressed but wasnt pressed last update
                xPressedSinceLastUpdate = true;
                OnXPressed?.Invoke();
            }
            else if (value && _xIsPressed) { // presed and was pressed last update
                xPressedSinceLastUpdate = false;
            }
            else if (!value && _xIsPressed) { // not pressed and was pressed last update
                xReleasedSinceLastUpdate = true;
            }
            else if (!value && !_xIsPressed) { // not pressed and wasnt pressed last update
                xReleasedSinceLastUpdate = false;
            }
            _xIsPressed = value;
        }
    }

    public XInputGamePadManager(int playerIndex) {
        this.playerIndex = (PlayerIndex)playerIndex;
    }

    public void UpdateState() {
        GamePadState state = GamePad.GetState(playerIndex);
        leftStickInput = new(state.ThumbSticks.Left.X, state.ThumbSticks.Left.Y);
        aIsPressed = state.Buttons.A == ButtonState.Pressed;
        xIsPressed = state.Buttons.X == ButtonState.Pressed;
    }
}