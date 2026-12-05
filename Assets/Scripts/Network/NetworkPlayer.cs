using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using XInputDotNetPure;

public class NetworkPlayer : NetworkBehaviour
{
    [SerializeField]
    private CourtInfo courtInfo;
    [SerializeField]
    private Camera playerCamera;

    // https://discussions.unity.com/t/how-to-use-input-system-together-with-netcode-for-gameobjects/260546
    [SerializeField]
    private PlayerInput playerInput;
    [SerializeField]
    public NetworkController controller;

    private InputAction move;
    private InputAction dash;
    private InputAction swing;

    [SerializeField]
    private InputManager inputManager;

    private void Awake() {
        controller = GetComponent<NetworkController>();
        inputManager.enabled = false;
        playerInput.enabled = false;
    }

    private void Start() {
        if (IsOwner) {
            RegisterPlayerWithReferee();
        }
    }

    private void FixedUpdate() {
        // only process inputs on localobjects with enabled input managers
        if (inputManager.enabled) {
            InputList inputs = inputManager.GetInput();
            controller.HandleInput(inputs);
        }
    }

    public override void OnNetworkSpawn() {
        playerCamera.gameObject.SetActive(false);
        GetComponent<MeshRenderer>().sharedMaterial = courtInfo.GetSideColor(OwnerClientId - 1);
        controller.SetASide(OwnerClientId == 1);

        inputManager.Clear();

        if (IsOwner) {
            SetInitialPosition();
        }

        else {
            controller.enabled = false;
        }

        if (IsOwner) {
            playerCamera.transform.parent = null;
            courtInfo.SetCameraPosition(OwnerClientId, playerCamera);
            // ReSharper disable once Unity.PerformanceCriticalCodeCameraMain
            Camera.main.gameObject.SetActive(false);
            playerCamera.gameObject.SetActive(true);

            inputManager.enabled = true;
            if (OwnerClientId == 1) {
                inputManager.InitializeControlScheme(InputManager.ControlScheme.Gamepad, g: new(0));
            }
            if (OwnerClientId == 2) {
                playerInput.enabled = true;
                playerInput.SwitchCurrentControlScheme(Keyboard.current, Mouse.current);
                inputManager.InitializeControlScheme(InputManager.ControlScheme.KeyboardMouse, playerInput);
            }
        }
    }

    private void RegisterPlayerWithReferee() {
        if (NetworkReferee.instance && IsSpawned) {
            if (OwnerClientId == 1) NetworkReferee.instance.RegisterPlayerARpc(this);
            if (OwnerClientId == 2) NetworkReferee.instance.RegisterPlayerBRpc(this);
        }
    }

    private void Move(InputList inputs) {
        Vector3 direction = InputManager.ConvertInputToNormalizedDirection(inputs);
        controller.Move(direction);
    }

    [Rpc(SendTo.Server)]
    private void MoveRpc(InputList inputs) {
        Move(inputs);
    }

    private void Swing(InputList inputs) {
        if (InputManager.InputHasSwing(inputs)) {
            controller.Swing();
        }
    }

    [Rpc(SendTo.NotOwner)]
    private void SwingRpc(InputList inputs) {
        Swing(inputs);
    }

    public void SetInitialPosition() {
        controller.SetYRotation(OwnerClientId == 1 ? 180f : 0f);
        Vector3 initPosition = courtInfo.GetSideStartPosition(OwnerClientId);
        controller.SetPosition(initPosition);
        SetPositionServerRpc(initPosition);
    }

    [Rpc(SendTo.Server)]
    private void SetPositionServerRpc(Vector3 position) {
        controller.SetPosition(position);
    }
}