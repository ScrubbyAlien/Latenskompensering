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

    private Coroutine gameLoop;

    private void Awake() {
        instance = this;

        playerARef = new();
        playerBRef = new();

        allPlayersConnected = new (() => playerA && playerB);
        untilBallDies = new (() => ballDied);
        untilBallDespawns = new (() => !ballInPlay);

        scoreA = new(0);
        scoreB = new(0);
    }

    public override void OnNetworkSpawn() {
        nm = NetworkManager.Singleton;

        playerARef.OnValueChanged += UpdatePlayerA;
        playerBRef.OnValueChanged += UpdatePlayerB;
        playerARef.Value.TryGet(out playerA);
        playerBRef.Value.TryGet(out playerB);

        if (IsServer) {
            Debug.Log("start coroutine");
            gameLoop = StartCoroutine(GameLoop());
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
            ballInPlay.EnterServeStateRpc(startingPlayer);
            yield return untilBallDies;
            // check win condition
            if (scoreA.Value >= maxScore || scoreB.Value >= maxScore) break;
            yield return untilBallDespawns;
            gameLoop = null;
        }
    }

    private void PutBallInPlay() {
        if (!IsServer) return;
        Debug.Log("instantiate ball");
        ballInPlay = Instantiate(ballPrefab, Vector3.up * 3f, Quaternion.identity);
        Debug.Log("spawn ball");
        ballInPlay.GetComponent<NetworkObject>().Spawn();
        ballInPlay.SetRefereeRpc(this);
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

    public void RestartGame() {
        if (gameLoop != null) return;
        scoreA.Value = 0;
        scoreB.Value = 0;
        ResetPlayers();
        gameLoop = StartCoroutine(GameLoop());
    }

    public void ResetPlayers() {
        if (IsServer) {
            ResetPlayer(playerA);
            ResetPlayer(playerB);
        }
    }

    private void ResetPlayer(NetworkPlayer player) {
        if (IsServer && player) {
            player.controller.SetPosition(courtInfo.GetSideStartPosition(player.OwnerClientId));
        }
    }

    public bool GetNetworkPlayerByClientId(ulong clientId, out NetworkPlayer player) {
        player = null;
        if (playerA && clientId == playerA.OwnerClientId) player = playerA;
        if (playerB && clientId == playerB.OwnerClientId) player = playerB;
        return player;
    }

    public bool GetOpponentPlayerByClientId(ulong clientId, out NetworkPlayer opponentPlayer) {
        if (clientId == 1) {
            return GetNetworkPlayerByClientId(2, out opponentPlayer);
        }
        else {
            return GetNetworkPlayerByClientId(1, out opponentPlayer);
        }
    }

    #region Register Clients

    private void UpdatePlayerA(NetworkBehaviourReference _, NetworkBehaviourReference newPlayerRef) {
        newPlayerRef.TryGet(out playerA);
        playerBRef.Value.TryGet(out playerB);
        // Debug.Log($"Player A: {playerA}");
    }

    private void UpdatePlayerB(NetworkBehaviourReference _, NetworkBehaviourReference newPlayerRef) {
        newPlayerRef.TryGet(out playerB);
        playerARef.Value.TryGet(out playerA);
        // Debug.Log($"Player B: {playerB}");
    }

    [Rpc(SendTo.Server)]
    public void RegisterPlayerARpc(NetworkBehaviourReference playerRef) {
        playerARef.Value = playerRef;
        playerRef.TryGet(out NetworkPlayer player);
        AssertCorrectClientIds(player.OwnerClientId, playerA.OwnerClientId);
        // Debug.Log($"Registered Player A from client {playerA.OwnerClientId}");
    }

    [Rpc(SendTo.Server)]
    public void RegisterPlayerBRpc(NetworkBehaviourReference playerRef) {
        playerBRef.Value = playerRef;
        playerRef.TryGet(out NetworkPlayer player);
        AssertCorrectClientIds(player.OwnerClientId, playerB.OwnerClientId);
        // Debug.Log($"Registered Player B from client {playerB.OwnerClientId}");
    }

    private void AssertCorrectClientIds(ulong id1, ulong id2) {
        Debug.Assert(id1 == id2, "non matching client ids");
    }

    #endregion
}