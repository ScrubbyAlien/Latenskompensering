using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class NetworkBall : NetworkBehaviour
{
    [SerializeField]
    private bool colliderScaling;
    [SerializeField]
    private float additionalRadiusPerSecond = 1;
    [SerializeField]
    private bool timeDelay;
    [SerializeField]
    private float timeDelayPerSecond = 1;
    private float delayedDeathTime;
    private bool timeDelayed;
    private bool delayedInBounds;

    [SerializeField]
    private SphereCollider sphereCollider;
    private float baseRadius;

    private Dictionary<ulong, FloatWindow> clientPing;

    public event Action<NetworkPlayer, bool> BallDied;
    private Rigidbody body;
    private NetworkReferee referee;

    [SerializeField]
    private float maxSpeed;
    [SerializeField]
    private float lingerTime;

    [SerializeField, Header("Shadow Parameters")]
    private Transform shadow;
    [SerializeField]
    private float minSizeHeight, maxSizeHeight, minSize, maxSize;
    private float shadowThickness;

    public bool dead { get; private set; }
    private float despawnTime;

    [HideInInspector]
    public NetworkPlayer lastPlayerHit;
    [Rpc(SendTo.Everyone)]
    public void SetLastPlayerHitRpc(NetworkBehaviourReference lastPlayerRef) {
        lastPlayerRef.TryGet(out lastPlayerHit);
    }

    public Vector3 velocity => body.linearVelocity;
    public bool beingServed { get; private set; }
    public NetworkPlayer servingPlayer { get; private set; }

    [Rpc(SendTo.Server)]
    private void PongRpc(float sendTime, ulong clientId) {
        float ping = (NetworkManager.ServerTime - sendTime).TimeAsFloat;
        clientPing[clientId].Push(ping);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PingRpc(float sendTime) {
        PongRpc(sendTime, NetworkManager.LocalClientId);
    }

    private void Awake() {
        body = GetComponent<Rigidbody>();
        shadowThickness = shadow.transform.localScale.y;
        clientPing = new() {
            { 1, new (30) },
            { 2, new (30) },
        };
        baseRadius = sphereCollider.radius;
    }

    public override void OnNetworkSpawn() {
        if (IsServer) {
            shadow.gameObject.SetActive(false);
        }
    }

    private void Update() {
        if (IsClient) { // update shadow only on client
            shadow.position = transform.position.XZ();
            float t = Mathf.InverseLerp(minSizeHeight, maxSizeHeight, transform.position.y);
            float size = Mathf.Lerp(minSize, maxSize, t);
            shadow.localScale = new (size, shadowThickness, size);
        }

        if (IsServer) {
            if (dead && Time.time > despawnTime) {
                DestroyRpc();
            }

            if (transform.position.sqrMagnitude > 1000) {
                BallDied?.Invoke(lastPlayerHit, false);
                Die();
            }
        }
    }

    private void FixedUpdate() {
        if (IsServer) {
            PingRpc(NetworkManager.ServerTime.TimeAsFloat);
        }

        if (beingServed) {
            sphereCollider.radius = baseRadius;
            if (IsServer) transform.position = servingPlayer.controller.ServePosition();
        }
        else if (IsServer && !dead) {
            if (colliderScaling) {
                if (referee.GetOpponentPlayerByClientId(lastPlayerHit.OwnerClientId, out NetworkPlayer opponent)) {
                    ulong targetClientId = opponent.OwnerClientId;
                    float averageRTT = clientPing[targetClientId].Average();
                    float bonus = averageRTT * additionalRadiusPerSecond / transform.localScale.x;
                    sphereCollider.radius = baseRadius + bonus;
                    // Debug.Log($"additionalRadius {bonus} based on ping {rtt:0.000}");
                }
            }

            if (timeDelay && timeDelayed) {
                Debug.Log("waiting");
                if (NetworkManager.ServerTime.TimeAsFloat > delayedDeathTime) {
                    Die();
                    if (!delayedInBounds) {
                        BallDied?.Invoke(lastPlayerHit, false);
                    }
                    else {
                        bool ownCourt = !((transform.position.z > 0) ^ lastPlayerHit.controller.playerA);
                        BallDied?.Invoke(lastPlayerHit, !ownCourt);
                    }
                }
            }
            else if (DeadCheck(out bool inBounds)) {
                if (timeDelay) {
                    if (referee.GetOpponentPlayerByClientId(lastPlayerHit.OwnerClientId, out NetworkPlayer opponent)) {
                        float averageRTT = clientPing[opponent.OwnerClientId].Average();
                        // delay by rtt scaled
                        delayedDeathTime = NetworkManager.LocalTime.TimeAsFloat + averageRTT * timeDelayPerSecond;
                        timeDelayed = true;
                        delayedInBounds = inBounds;
                        body.linearVelocity = Vector3.zero;
                        body.useGravity = false;
                        Debug.Log(delayedDeathTime);
                    }
                }
                else {
                    Die();
                    if (!inBounds) {
                        BallDied?.Invoke(lastPlayerHit, false);
                    }
                    else {
                        bool ownCourt = !((transform.position.z > 0) ^ lastPlayerHit.controller.playerA);
                        BallDied?.Invoke(lastPlayerHit, !ownCourt);
                    }
                }
            }
        }
    }

    private bool DeadCheck(out bool inBounds) {
        LayerMask courtLayer = LayerMask.GetMask("Court");
        LayerMask notCourtLayer = LayerMask.GetMask("NotCourt");
        float radius = baseRadius * transform.localScale.x;

        if (Physics.CheckSphere(transform.position, radius, courtLayer)) {
            inBounds = true;
            return true;
        }
        if (Physics.CheckSphere(transform.position, radius, notCourtLayer)) {
            inBounds = false;
            return true;
        }
        inBounds = false;
        return false;
    }

    // private void OnDrawGizmos() {
    //     if (!lastPlayerHit) return;
    //     if (referee.GetOpponentPlayerByClientId(lastPlayerHit.OwnerClientId, out NetworkPlayer opponent)) {
    //         ulong targetClientId = opponent.OwnerClientId;
    //         float rtt = clientPing[targetClientId].Average();
    //         float bonus = rtt * additionalRadiusPerSecond / transform.localScale.x;
    //         Gizmos.DrawSphere(transform.position, (baseRadius + bonus) * transform.localScale.x);
    //     }
    // }

    [Rpc(SendTo.Everyone)]
    public void EnterServeStateRpc(NetworkBehaviourReference player) {
        beingServed = true;
        servingPlayer = (NetworkPlayer)player;
        servingPlayer.controller.GetServe(this);
        if (IsServer) {
            // servingPlayer.controller.GetServe();
            body.isKinematic = true;
        }
    }

    [Rpc(SendTo.Everyone)]
    public void ExitServeStateRpc() {
        beingServed = false;
        servingPlayer.controller.ExecuteServe();
        servingPlayer = null;
        if (IsServer) {
            body.isKinematic = false;
        }
    }

    [Rpc(SendTo.Everyone)]
    public void SetRefereeRpc(NetworkBehaviourReference refereeRef) {
        refereeRef.TryGet(out referee);
    }

    public void LaunchToPosition(Vector3 destination, Vector3 netIntersection, float height) {
        if (dead) return;
        Vector3 difference = destination.XZ() - transform.position.XZ();
        Vector3 netDifference = netIntersection.XZ() - transform.position.XZ();

        // height will be set to 2 in the velocity rpc
        // max ensures no 2 * time is never zero a couple lines down
        Vector2 fixedPoint = new (netDifference.magnitude, Mathf.Max(height - transform.position.y, 0.01f));

        // messed around on desmos to get these values, too much algebra gd
        float distance = difference.magnitude;
        float a = fixedPoint.y / (fixedPoint.x * fixedPoint.x - distance * fixedPoint.x);
        float b = -a * distance;

        SecondDegreeFunction arc = new (a, b, 0);
        float maxHeight = arc.Evaluate(distance / 2);

        float time = 2 * Mathf.Sqrt(maxHeight / (-Physics.gravity.y * 2));
        float yVel = -Physics.gravity.y * time;

        Vector3 velocityHorizontal = difference / (2 * time);
        Vector3 velocityVertical = new (0, yVel, 0);
        Vector3 velocity = velocityVertical + velocityHorizontal;
        SetVelocityRpc(velocity);
    }

    [Rpc(SendTo.Server)]
    public void SetVelocityRpc(Vector3 velocity) {
        if (dead) return;

        if (timeDelay && timeDelayed) {
            Debug.Log("delayed successfully");
            timeDelayed = false;
            body.useGravity = true;
        }
        velocity = Vector3.ClampMagnitude(velocity, maxSpeed);
        body.linearVelocity = velocity;
    }

    private void Die() {
        dead = true;
        body.isKinematic = true;
        body.detectCollisions = false;
        despawnTime = Time.time + lingerTime;
    }

    [Rpc(SendTo.Everyone)]
    private void DestroyRpc() {
        Destroy(gameObject);
    }

    private struct SecondDegreeFunction
    {
        // ax2 + bx + c
        private float a;
        private float b;
        private float c;

        public SecondDegreeFunction(float a, float b, float c) {
            this.a = a;
            this.b = b;
            this.c = c;
        }

        public float Evaluate(float x) {
            return a * x * x + b * x + c;
        }

        public float Slope(float x) {
            return 2 * a * x + b;
        }
    }
}