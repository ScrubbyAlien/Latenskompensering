using System;
using UnityEngine;
using XInputDotNetPure;

public class XInputGamePadManager
{
    private PlayerIndex playerIndex;

    public Vector2 leftStickInput { get; private set; }
    public bool dPadUp { get; private set; }
    public bool dPadDown { get; private set; }
    public bool dPadRight { get; private set; }
    public bool dPadLeft { get; private set; }
    // public bool aPressedSinceLastUpdate { get; private set; }
    // public bool aReleasedSinceLastUpdate { get; private set; }
    // public bool xPressedSinceLastUpdate { get; private set; }
    // public bool xReleasedSinceLastUpdate { get; private set; }
    public bool faceButtonX { get; private set; }

    public XInputGamePadManager(int playerIndex) {
        this.playerIndex = (PlayerIndex)playerIndex;
    }

    public void UpdateState() {
        GamePadState state = GamePad.GetState(playerIndex);

        leftStickInput = new(state.ThumbSticks.Left.X, state.ThumbSticks.Left.Y);

        faceButtonX = IsPressed(state.Buttons.X);
        dPadUp = IsPressed(state.DPad.Up);
        dPadDown = IsPressed(state.DPad.Down);
        dPadRight = IsPressed(state.DPad.Right);
        dPadLeft = IsPressed(state.DPad.Left);
    }

    private static bool IsPressed(ButtonState buttonState) {
        return buttonState == ButtonState.Pressed;
    }
}