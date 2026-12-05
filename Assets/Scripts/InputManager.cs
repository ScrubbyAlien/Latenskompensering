using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

// using UnityEngine.PlayerLoop;

/// <summary>
/// Stores current and historical player input and allows that input to be queried.
/// Could be optimized to cache the input and re-read at the start of each frame instead of reading
/// when GetInput() is called. If this were used in more than one place, that would be necessary,
/// as it would otherwise result in multiple inputs being pushed into the history each frame.
/// </summary>
public class InputManager : MonoBehaviour
{
    private NetworkManager NetworkManager;
    private FrameHistory<InputList> m_HistoricalInput = new ();
    private InputList m_LastInput;
    private ControlScheme scheme;
    private PlayerInput keyboardAndMouseInput;
    private InputAction move;
    private InputAction swing;
    private XInputGamePadManager gamepadInput;

    private bool hasSwungSinceLastPoll;

    public void InitializeControlScheme(ControlScheme scheme, PlayerInput k = null, XInputGamePadManager g = null) {
        NetworkManager = NetworkManager.Singleton;
        this.scheme = scheme;
        switch (scheme) {
            case ControlScheme.KeyboardMouse:
                keyboardAndMouseInput = k;
                move = keyboardAndMouseInput.actions.FindAction("Move");
                swing = keyboardAndMouseInput.actions.FindAction("Swing");
                break;
            case ControlScheme.Gamepad:
                gamepadInput = g;
                break;
        }
    }

    private void Update() {
        if (gamepadInput != null) {
            gamepadInput.UpdateState();
        }
        if (!hasSwungSinceLastPoll && scheme != ControlScheme.Unpaired) {
            hasSwungSinceLastPoll = GetInputByControlScheme(InputList.Swing, scheme);
        }
    }

    /// <summary>
    /// Retrieve input for the current frame.
    /// </summary>
    /// <returns></returns>
    public InputList GetInput() {
        if (!NetworkManager.IsListening) {
            return 0;
        }

        InputList input = 0;
        if (GetInputByControlScheme(InputList.Forward, scheme)) {
            input |= InputList.Forward;
        }
        if (GetInputByControlScheme(InputList.Left, scheme)) {
            input |= InputList.Left;
        }
        if (GetInputByControlScheme(InputList.Backward, scheme)) {
            input |= InputList.Backward;
        }
        if (GetInputByControlScheme(InputList.Right, scheme)) {
            input |= InputList.Right;
        }
        if (hasSwungSinceLastPoll) {
            input |= InputList.Swing;
            hasSwungSinceLastPoll = false;
        }

        // To simulate checks for GetKeyDown while in FixedUpdate:
        // We store the unaltered input each frame. Then we alter the current frame's input
        // so that if these buttons were pressed, we remove them from the input we are going to
        // return and add to the history. That ensure no two input frames in a row contain these inputs,
        // while still letting us do the input polling within FixedUpdate.
        InputList lastInput = m_LastInput;
        m_LastInput = input;

        if ((lastInput & InputList.Swing) != 0) {
            input &= ~InputList.Swing;
        }

        m_HistoricalInput.Add(NetworkManager.LocalTime.Time, input);

        return input;
    }

    /// <summary>
    /// Remove historical input before the given time
    /// </summary>
    /// <param name="time"></param>
    public void RemoveBefore(double time) {
        m_HistoricalInput.RemoveBefore(time);
    }

    /// <summary>
    /// Retrieves historical inputs
    /// </summary>
    /// <returns></returns>
    public List<FrameHistory<InputList>.ItemFrameData> GetHistory() {
        return m_HistoricalInput.GetHistory();
    }

    /// <summary>
    /// Remove all items from the history
    /// </summary>
    public void Clear() {
        m_HistoricalInput.Clear();
    }

    public enum ControlScheme
    {
        Unpaired,
        KeyboardMouse,
        Gamepad,
    }

    private bool GetInputByControlScheme(InputList input, ControlScheme scheme) {
        switch (scheme) {
            case ControlScheme.Gamepad:
                switch (input) {
                    // invert beacuse of camera
                    case InputList.Forward: return gamepadInput.leftStickInput.y < 0 || gamepadInput.dPadDown;
                    case InputList.Right: return gamepadInput.leftStickInput.x < 0 || gamepadInput.dPadLeft;
                    case InputList.Backward: return gamepadInput.leftStickInput.y > 0 || gamepadInput.dPadUp;
                    case InputList.Left: return gamepadInput.leftStickInput.x > 0 || gamepadInput.dPadRight;
                    case InputList.Swing: return gamepadInput.faceButtonX;
                    default: return false;
                }
            case ControlScheme.KeyboardMouse:
                switch (input) {
                    case InputList.Forward: return move.ReadValue<Vector2>().y > 0;
                    case InputList.Right: return move.ReadValue<Vector2>().x > 0;
                    case InputList.Backward: return move.ReadValue<Vector2>().y < 0;
                    case InputList.Left: return move.ReadValue<Vector2>().x < 0;
                    case InputList.Swing: return swing.IsPressed();
                    default: return false;
                }
        }
        return false;
    }

    public static Vector3 ConvertInputToNormalizedDirection(InputList inputs) {
        Vector3 inputVector = Vector3.zero;
        if ((inputs & InputList.Forward) != 0) {
            inputVector += new Vector3(0, 0, 1);
        }
        if ((inputs & InputList.Backward) != 0) {
            inputVector += new Vector3(0, 0, -1);
        }
        if ((inputs & InputList.Left) != 0) {
            inputVector += new Vector3(-1, 0, 0);
        }
        if ((inputs & InputList.Right) != 0) {
            inputVector += new Vector3(1, 0, 0);
        }
        return inputVector.normalized;
    }

    public static bool InputHasSwing(InputList inputs) {
        return (inputs & InputList.Swing) != 0;
    }
}

/// <summary>
/// Simple enum representing the player inputs that are used by this little demo.
/// Quick and efficient to send over the network when no analog inputs are needed (all inputs are binary on or off)
/// </summary>
[Flags]
public enum InputList
{
    Forward = 1 << 0,
    Left = 1 << 1,
    Backward = 1 << 2,
    Right = 1 << 3,
    Swing = 1 << 4,
}