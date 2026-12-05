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
public class AnticipatedNetworkPlayer : NetworkBehaviour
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
    [SerializeField]
    private AnticipatedNetworkTransform anticipatedTransform;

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
        controller.SetYPosition(1);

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

        TransformState prev = anticipatedTransform.PreviousAnticipatedState;
        if (IsOwner || IsServer) AnticipatePosition(controller.bodyPosition);
        TransformState authority = anticipatedTransform.AuthoritativeState;
        if (IsClient) anticipatedTransform.Smooth(authority, prev, 0.2f);
        if (IsServer) anticipatedTransform.Smooth(prev, authority, 0.2f);
    }

    public override void OnNetworkSpawn() {
        playerCamera.gameObject.SetActive(false);
        GetComponent<MeshRenderer>().sharedMaterial = courtInfo.GetSideColor(OwnerClientId - 1);
        controller.SetASide(OwnerClientId == 1);

        if (IsOwner || IsServer) {
            SetInitialPosition();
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
            MoveController(moveInput);
            MoveRpc(moveInput);
        }
    }

    [Rpc(SendTo.NotMe)]
    private void MoveRpc(Vector2 moveInput) {
        MoveController(moveInput);
    }

    private void MoveController(Vector2 input) {
        controller.Move(input);
    }

    private void SwingCallback(InputAction.CallbackContext context) {
        SwingCallback();
    }

    private void SwingCallback() {
        if (IsOwner) {
            Swing();
            SwingRpc();
        }
    }

    [Rpc(SendTo.NotMe)]
    private void SwingRpc() {
        Swing();
    }

    private void Swing() {
        controller.Swing();
    }

    public void SetInitialPosition() {
        controller.SetYRotation(OwnerClientId == 1 ? 180f : 0f);
        Vector3 initPosition = courtInfo.GetSideStartPosition(OwnerClientId);
        AnticipatePosition(initPosition);
    }

    public void AnticipatePosition(Vector3 position) {
        SetPosition(position);
        if (!IsServer) {
            SetPositionServerRpc(position);
        }
    }

    [Rpc(SendTo.NotMe)]
    private void SetPositionServerRpc(Vector3 position) {
        SetPosition(position);
    }

    private void SetPosition(Vector3 position) {
        anticipatedTransform.AnticipateMove(position);
    }
}