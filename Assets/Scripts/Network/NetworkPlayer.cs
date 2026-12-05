using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using TransformState = Unity.Netcode.Components.AnticipatedNetworkTransform.TransformState;
using UnityEngine;
using UnityEngine.InputSystem;
using XInputDotNetPure;

[RequireComponent(typeof(Controller))]
public class NetworkPlayer : NetworkBehaviour
{
    [SerializeField]
    private CourtInfo courtInfo;
    [SerializeField]
    private Camera playerCamera;

    // https://discussions.unity.com/t/how-to-use-input-system-together-with-netcode-for-gameobjects/260546
    [SerializeField]
    private PlayerInput playerInput;
    [HideInInspector]
    public Controller controller;

    private InputAction move;
    private InputAction dash;
    private InputAction swing;

    private XInputGamePadManager gamePadManager;

    private void Awake() {
        controller = GetComponent<Controller>();
    }

    private void Start() {
        if (IsOwner) {
            RegisterPlayerWithReferee();
        }
    }

    private void Update() {
        if (IsOwner && OwnerClientId == 1) {
            // convert gamepad data
            // https://github.com/speps/XInputDotNet 
            gamePadManager.UpdateState();
        }
    }

    private void FixedUpdate() {
        if (IsServer) {
            controller.SetYPosition(1);
        }

        if (IsOwner) {
            Vector2 input = Vector2.zero;
            if (OwnerClientId == 1 && gamePadManager != null) {
                input = gamePadManager.leftStickInput;
                input *= -1; // adjust for rotation of camera
            }
            else if (OwnerClientId == 2) {
                input = move.ReadValue<Vector2>();
            }
            Move(input);
        }
    }

    public override void OnNetworkSpawn() {
        playerCamera.gameObject.SetActive(false);
        GetComponent<MeshRenderer>().sharedMaterial = courtInfo.GetSideColor(OwnerClientId - 1);
        controller.SetASide(OwnerClientId == 1);

        if (IsServer) {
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

            if (OwnerClientId == 1) {
                gamePadManager = new (0);
                // gamePadManager.OnAPressed += DashRpc;
                gamePadManager.OnXPressed += SwingCallback;
            }
            if (OwnerClientId == 2) {
                playerInput.enabled = true;
                playerInput.SwitchCurrentControlScheme(Keyboard.current, Mouse.current);
                move = playerInput.actions.FindAction("Move");
                dash = playerInput.actions.FindAction("Dash");
                swing = playerInput.actions.FindAction("Swing");

                // dash.performed += DashCallback;
                swing.performed += SwingCallback;
            }
        }
    }

    private void RegisterPlayerWithReferee() {
        if (NetworkReferee.instance && IsSpawned) {
            if (OwnerClientId == 1) NetworkReferee.instance.RegisterPlayerARpc(this);
            if (OwnerClientId == 2) NetworkReferee.instance.RegisterPlayerBRpc(this);
        }
    }

    private void Move(Vector2 moveInput) {
        if (IsOwner) {
            MoveRpc(moveInput);
        }
    }

    [Rpc(SendTo.Server)]
    private void MoveRpc(Vector2 moveInput) {
        controller.Move(moveInput);
    }

    private void SwingCallback(InputAction.CallbackContext context) {
        SwingCallback();
    }

    private void SwingCallback() {
        SwingRpc();
    }

    [Rpc(SendTo.Server)]
    private void SwingRpc() {
        controller.Swing();
    }

    public void SetInitialPosition() {
        controller.SetYRotation(OwnerClientId == 1 ? 180f : 0f);
        Vector3 initPosition = courtInfo.GetSideStartPosition(OwnerClientId);
        SetPositionServerRpc(initPosition);
    }

    [Rpc(SendTo.Server)]
    private void SetPositionServerRpc(Vector3 position) {
        Debug.Log(position);
        transform.position = position;
    }
}