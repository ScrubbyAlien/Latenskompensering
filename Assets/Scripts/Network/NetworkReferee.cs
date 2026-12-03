using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

public class NetworkReferee : NetworkBehaviour
{
    public static NetworkReferee instance;

    private NetworkManager nm;

    private NetworkVariable<NetworkBehaviourReference> playerARef, playerBRef;

    // private NetworkVariable<ulong> playerAClientId, playerBClientId;
    private NetworkPlayer playerA, playerB;
    private ulong playerAnoid => playerA.NetworkObjectId;
    private ulong playerBnoid => playerB.NetworkObjectId;
    [HideInInspector]
    public NetworkVariable<int> scoreA, scoreB;

    [SerializeField]
    private CourtInfo courtInfo;

    [SerializeField]
    private NetworkBall ballPrefab;
    private NetworkBall ballInPlay;
    private bool ballDied;

    [SerializeField]
    private int winScore, maxScore;
    private bool playerAServes;

    private WaitUntil allPlayersConnected;
    private WaitUntil untilBallDies;
    private WaitUntil untilBallDespawns;

    private Dictionary<(ulong client, ulong noid), Vector2> clientInputs;

    private void Awake() {
        instance = this;

        playerARef = new();
        playerBRef = new();

        allPlayersConnected = new (() => playerA && playerB);
        untilBallDies = new (() => ballDied);
        untilBallDespawns = new (() => !ballInPlay);

        clientInputs = new();

        scoreA = new(0);
        scoreB = new(0);
    }

    public override void OnNetworkSpawn() {
        nm = NetworkManager.Singleton;
        playerARef.OnValueChanged += UpdatePlayerA;
        playerBRef.OnValueChanged += UpdatePlayerB;

        GetExistingClientInputsRpc();

        if (IsServer) {
            Debug.Log("start coroutine");
            StartCoroutine(GameLoop());
        }
    }

    private IEnumerator GameLoop() {
        yield return allPlayersConnected;
        Debug.Log("start game");
        playerAServes = Random.value < 0.5f;
        while (true) {
            Debug.Log($"{(playerAServes ? "Player A" : "Player B")} serves.");
            PutBallInPlay();
            NetworkPlayer startingPlayer = playerAServes ? playerA : playerB;
            ballInPlay.EnterServeStateRpc(startingPlayer.OwnerClientId);
            yield return untilBallDies;
            // check win condition
            if (Mathf.Abs(scoreA.Value - scoreB.Value) >= 2 &&
                (scoreA.Value >= winScore || scoreB.Value >= winScore)) {
                break;
            }
            if (scoreA.Value >= maxScore || scoreB.Value >= maxScore) break;

            yield return untilBallDespawns;
        }
    }

    private void PutBallInPlay() {
        if (!IsServer) return;
        Debug.Log("instantiate ball");
        ballInPlay = Instantiate(ballPrefab, Vector3.up * 3f, Quaternion.identity);
        Debug.Log("spawn ball");
        ballInPlay.GetComponent<NetworkObject>().Spawn();
        ballDied = false;
        ballInPlay.BallDied += HandleBallDeath;
    }

    private void HandleBallDeath(NetworkPlayer lastPlayerHit, bool lastPlayerScored) {
        ballDied = true;
        ballInPlay.BallDied -= HandleBallDeath;

        if (lastPlayerHit == playerA && lastPlayerScored) {
            scoreA.Value++;
        }
        else if (lastPlayerHit == playerB && !lastPlayerScored) {
            scoreA.Value++;
        }
        else {
            scoreB.Value++;
            playerAServes = false;
            Debug.Log("Player B scored");
            return;
        }

        playerAServes = true;
        Debug.Log("Player A scored");
    }

    public void ResetPlayers() {
        if (IsServer) {
            ResetPlayer(playerA);
            ResetPlayer(playerB);
        }
    }

    private void ResetPlayer(NetworkPlayer player) {
        if (IsServer && player) {
            player.SetPositionRpc(courtInfo.GetSideStartPosition(player.OwnerClientId));
        }
    }

    public bool GetNetworkPlayerByClientId(ulong clientId, out NetworkPlayer player) {
        player = null;
        if (playerA && clientId == playerA.OwnerClientId) player = playerA;
        if (playerB && clientId == playerB.OwnerClientId) player = playerB;
        return player;
    }

    #region Client Input

    [Rpc(SendTo.Server)]
    private void GetExistingClientInputsRpc() {
        foreach ((ulong clientId, ulong noid) in clientInputs.Keys.ToArray()) {
            RegisterClientInputRpc(clientId, noid);
        }
    }

    [Rpc(SendTo.Everyone)]
    public void RegisterClientInputRpc(ulong clientId, ulong noid) {
        clientInputs.TryAdd((clientId, noid), Vector2.zero);
    }

    public Vector2 GetClientInput(ulong clientId, ulong noid) {
        if (clientInputs.ContainsKey((clientId, noid))) {
            return clientInputs[(clientId, noid)];
        }
        else {
            Debug.Log($"key: {(clientId, noid)} doesn't exist in dict");
            return Vector2.zero;
        }
    }

    [Rpc(SendTo.Everyone)]
    public void UpdateClientInputRpc(ulong clientId, ulong noid, Vector2 input) {
        if (!clientInputs.ContainsKey((clientId, noid))) clientInputs.Add((clientId, noid), input);
        clientInputs[(clientId, noid)] = input;
    }

    public Vector2 AdjudicateInput(ulong clientId, ulong noid) {
        Vector2 client1Input = GetClientInput(1, noid);
        Vector2 client2Input = Vector2.zero;
        if (clientInputs.Count == 4) client2Input = GetClientInput(2, noid);
        Vector2 input = Vector2.zero;
        if (client1Input != Vector2.zero) input = client1Input;
        if (client2Input != Vector2.zero) input = client2Input;
        return input;
    }

    #endregion

    #region Register Clients

    private void UpdatePlayerA(NetworkBehaviourReference _, NetworkBehaviourReference newPlayerRef) {
        newPlayerRef.TryGet(out playerA);
    }

    private void UpdatePlayerB(NetworkBehaviourReference _, NetworkBehaviourReference newPlayerRef) {
        newPlayerRef.TryGet(out playerB);
    }

    [Rpc(SendTo.Server)]
    public void RegisterPlayerARpc(NetworkBehaviourReference playerRef) {
        playerARef.Value = playerRef;
        playerRef.TryGet(out NetworkPlayer player);
        AssertCorrectClientIds(player.OwnerClientId, playerA.OwnerClientId);
        Debug.Log($"Registered Player A from client {playerA.OwnerClientId}");
    }

    [Rpc(SendTo.Server)]
    public void RegisterPlayerBRpc(NetworkBehaviourReference playerRef) {
        playerBRef.Value = playerRef;
        playerRef.TryGet(out NetworkPlayer player);
        AssertCorrectClientIds(player.OwnerClientId, playerB.OwnerClientId);
        Debug.Log($"Registered Player B from client {playerB.OwnerClientId}");
    }

    private void AssertCorrectClientIds(ulong id1, ulong id2) {
        Debug.Assert(id1 == id2, "non matching client ids");
    }

    #endregion
}