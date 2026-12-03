using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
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
        controller.EndOfFixedUpdate += EndOfFixedUpdate;
    }

    private void Start() {
        if (IsOwner) {
            RegisterPlayerWithReferee();
            // PairAllPlayersRpc((int)OwnerClientId);
        }
    }

    private void Update() {
        controller.SetYPosition(1);

        if (IsOwner) {
            Vector2 input = Vector2.zero;
            if (OwnerClientId == 1) {
                input = move.ReadValue<Vector2>();
                input *= -1; // adjust for rotation of camera
            }
            else if (OwnerClientId == 2 && gamePadManager != null) {
                // convert gamepad data
                // https://github.com/speps/XInputDotNet 
                gamePadManager.UpdateState();
                input = gamePadManager.leftStickInput;
                if (gamePadManager.aPressedSinceLastUpdate) {
                    Dash();
                }
                if (gamePadManager.xPressedSinceLastUpdate) {
                    Swing();
                }
            }
            Move(input);
        }
    }

    private void EndOfFixedUpdate() {
        if (IsOwner) {
            SyncPositionRpc(NetworkObjectId, transform.position);
        }
    }

    public override void OnNetworkSpawn() {
        playerCamera.gameObject.SetActive(false);
        GetComponent<MeshRenderer>().sharedMaterial = courtInfo.GetSideColor(OwnerClientId - 1);
        controller.SetASide(OwnerClientId == 1);

        SetInitialPosition();

        if (IsOwner) {
            playerCamera.transform.parent = null;
            courtInfo.SetCameraPosition(OwnerClientId, playerCamera);
            // ReSharper disable once Unity.PerformanceCriticalCodeCameraMain
            Camera.main.gameObject.SetActive(false);
            playerCamera.gameObject.SetActive(true);

            if (OwnerClientId == 1) {
                playerInput.enabled = true;
                playerInput.SwitchCurrentControlScheme(Keyboard.current, Mouse.current);
                move = playerInput.actions.FindAction("Move");
                dash = playerInput.actions.FindAction("Dash");
                swing = playerInput.actions.FindAction("Swing");

                dash.performed += DashCallHandle;
                swing.performed += SwingCallHandle;
            }
            else if (OwnerClientId == 2) {
                gamePadManager = new (0);
            }
        }

        // if (IsClient) {
        //     NetworkReferee.instance.RegisterClientInputRpc(NetworkManager.LocalClientId, NetworkObjectId);
        // }
    }

    // [Rpc(SendTo.ClientsAndHost)]
    // private void PairAllPlayersRpc(int numPlayers) {
    //     PlayerInput.GetPlayerByIndex(0).SwitchCurrentControlScheme(Keyboard.current, Mouse.current);
    //     // if (numPlayers > 1) PlayerInput.GetPlayerByIndex(1).SwitchCurrentControlScheme(Gamepad.current);
    // }

    private void RegisterPlayerWithReferee() {
        if (NetworkReferee.instance && IsSpawned) {
            if (OwnerClientId == 1) NetworkReferee.instance.RegisterPlayerARpc(this);
            if (OwnerClientId == 2) NetworkReferee.instance.RegisterPlayerBRpc(this);
        }
    }

    #region Move

    private void Move(Vector2 moveInput /*, ulong clientId, ulong noid*/) {
        controller.Move(moveInput);
        // NetworkReferee referee = NetworkReferee.instance;
        // referee.UpdateClientInputRpc(clientId, noid, moveInput);
        // Vector2 input = referee.AdjudicateInput(clientId, noid);

        // if (NetworkObjectId == noid) {
        //     // controller.Move(referee.AdjudicateInput(clientId, noid));
        // }
        // // MoveControllerRpc(input, NetworkObjectId);
    }

    // [Rpc(SendTo.NotMe)]
    // public void MoveControllerRpc(Vector2 moveInput, ulong noid) {
    //     if (NetworkObjectId == noid) {
    //         controller.Move(moveInput);
    //     }
    // }

    // [Rpc(SendTo.ClientsAndHost)]
    // private void MoveControllerSyncRpc(Vector2 moveInput, ulong noid) {
    //     if (NetworkObjectId == noid) {
    //         controller.Move(moveInput);
    //     }
    // }

    #endregion

    #region Dash

    private void DashCallHandle(InputAction.CallbackContext context) {
        Dash();
    }

    private void Dash() {
        DashRpc();
        // if (IsClient) {
        // }
    }

    [Rpc(SendTo.Owner)]
    public void DashRpc() {
        controller.Dash();
        // DashSyncRpc(NetworkObjectId);
    }

    // [Rpc(SendTo.NotMe)]
    // private void DashSyncRpc(ulong noid) {
    //     if (NetworkObjectId == noid) {
    //         controller.Dash();
    //     }
    // }

    #endregion

    #region Swing

    private void SwingCallHandle(InputAction.CallbackContext context) {
        Swing();
    }

    private void Swing() {
        SwingRpc();
    }

    [Rpc(SendTo.Owner)]
    public void SwingRpc() {
        controller.Swing();
        SwingSyncRpc(NetworkObjectId);
    }

    [Rpc(SendTo.NotMe)]
    private void SwingSyncRpc(ulong noid) {
        if (NetworkObjectId == noid) {
            controller.Swing();
        }
    }

    #endregion

    #region Position

    private void SetInitialPosition() {
        if (OwnerClientId == 1) {
            controller.SetYRotation(180f);
        }
        if (IsOwner) {
            SetPositionRpc(courtInfo.GetSideStartPosition(OwnerClientId));
        }
    }

    [Rpc(SendTo.Owner)]
    public void SetPositionRpc(Vector3 position) {
        controller.SetPosition(position);
        SyncPositionRpc(NetworkObjectId, transform.position);
    }

    [Rpc(SendTo.NotMe)]
    private void SyncPositionRpc(ulong noid, Vector3 position) {
        if (NetworkObjectId == noid) {
            controller.SetPosition(position);
        }
    }

    #endregion
}