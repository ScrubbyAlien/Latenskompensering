using System;
using System.Collections;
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
    private int scoreA, scoreB;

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

    private void Awake() {
        instance = this;

        playerARef = new NetworkVariable<NetworkBehaviourReference>();
        playerBRef = new NetworkVariable<NetworkBehaviourReference>();

        allPlayersConnected = new WaitUntil(() => playerA && playerB);
        untilBallDies = new WaitUntil(() => ballDied);
        untilBallDespawns = new WaitUntil(() => !ballInPlay);
    }

    public override void OnNetworkSpawn() {
        nm = NetworkManager.Singleton;
        playerARef.OnValueChanged += UpdatePlayerA;
        playerBRef.OnValueChanged += UpdatePlayerB;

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
            if (Mathf.Abs(scoreA - scoreB) >= 2 && (scoreA >= winScore || scoreB >= winScore)) break;
            if (scoreA >= maxScore || scoreB >= maxScore) break;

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
            scoreA++;
        }
        else if (lastPlayerHit == playerB && !lastPlayerScored) {
            scoreA++;
        }
        else {
            scoreB++;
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
        if (!IsServer || !player) return;
        player.SetPositionRpc(player.NetworkObjectId, courtInfo.GetSideStartPosition(player.OwnerClientId));
    }

    public bool GetNetworkPlayerByClientId(ulong clientId, out NetworkPlayer player) {
        player = null;
        if (playerA && clientId == playerA.OwnerClientId) player = playerA;
        if (playerB && clientId == playerB.OwnerClientId) player = playerB;
        return player;
    }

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