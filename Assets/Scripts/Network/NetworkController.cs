using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using TransformState = Unity.Netcode.Components.AnticipatedNetworkTransform.TransformState;
using UnityEngine;

public class NetworkController : NetworkBehaviour
{
    // https://github.com/Unity-Technologies/com.unity.multiplayer.samples.bitesize/tree/main/Experimental/Anticipation%20Sample
    [SerializeField]
    private AnticipatedNetworkTransform aNetTransform;
    [SerializeField]
    private float maxSpeed;
    [SerializeField]
    private float smoothTime, smoothDistance;

    [SerializeField]
    private Animator animator;

    [SerializeField]
    private bool isASidePlayer;
    public bool playerA => isASidePlayer;
    [SerializeField]
    private NetworkRaquet raquet;
    public NetworkRaquet playerRaquet => raquet;
    [SerializeField]
    private Transform serveHandle;
    [SerializeField]
    private BoxCollider boxCollider;
    [SerializeField]
    private InputManager inputManager;
    private Vector3 boxCenter => boxCollider.center;
    private Vector3 boxHalfExtents => boxCollider.bounds.extents / 2;
    private LayerMask wallLayer => LayerMask.GetMask("Wall");

    public override void OnNetworkSpawn() {
        SetASide(OwnerClientId == 1);
        SetYRotation(OwnerClientId == 1 ? 180f : 0f);
    }

    // received every fixed update on owner object
    public void HandleInput(InputList inputs) {
        ExecuteInput(inputs);
        ExecuteInputRpc(inputs);
    }

    private void ExecuteInput(InputList inputs) {
        Vector3 direction = InputManager.ConvertInputToNormalizedDirection(inputs);
        Move(direction);
        if (InputManager.InputHasSwing(inputs)) Swing();
    }

    [Rpc(SendTo.Server)]
    private void ExecuteInputRpc(InputList inputs) {
        ExecuteInput(inputs);
    }

    public void Move(Vector3 direction) {
        Vector3 newPosition = transform.position + direction * (maxSpeed * Time.fixedDeltaTime);
        if (!Physics.CheckBox(newPosition + boxCenter, boxHalfExtents, Quaternion.identity, wallLayer)) {
            aNetTransform.AnticipateMove(newPosition);
        }
        else {
            aNetTransform.AnticipateMove(transform.position);
        }
    }

    public void Swing() {
        if (IsPlayingSwingAnimation()) return;
        animator?.SetTrigger("swing");
    }

    private bool IsPlayingSwingAnimation() {
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        return currentState.IsName("swing") && currentState.normalizedTime < 1f;
    }

    public override void OnReanticipate(double lastRoundTripTime) {
        TransformState previousState = aNetTransform.PreviousAnticipatedState;

        double authorityTime = NetworkManager.LocalTime.Time - lastRoundTripTime;

        foreach (FrameHistory<InputList>.ItemFrameData item in inputManager.GetHistory()) {
            if (item.Time <= authorityTime) {
                continue;
            }

            ExecuteInput(item.Item);
        }

        inputManager.RemoveBefore(authorityTime);

        if (smoothTime != 0f) {
            float sqDist = Vector3.SqrMagnitude(previousState.Position - aNetTransform.AnticipatedState.Position);
            if (sqDist < 0.25f * 0.25f) {
                aNetTransform.AnticipateState(previousState);
            }
            else if (sqDist < smoothDistance * smoothDistance) {
                aNetTransform.Smooth(previousState, aNetTransform.AnticipatedState, smoothTime);
            }
        }
    }

    public Vector3 ServePosition() {
        return serveHandle.position;
    }

    public void SetASide(bool isPlayerA) {
        isASidePlayer = isPlayerA;
    }

    public void SetPosition(Vector3 position) {
        aNetTransform.AnticipateMove(position);
        if (!IsServer) {
            SetPositionRpc(position);
        }
    }

    [Rpc(SendTo.Server)]
    private void SetPositionRpc(Vector3 position) {
        aNetTransform.AnticipateMove(position);
    }

    public void SetYRotation(float y) {
        aNetTransform.AnticipateRotate(Quaternion.Euler(0, y, 0));
    }
}