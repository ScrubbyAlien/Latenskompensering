using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class NetworkPingDisplay : NetworkBehaviour
{
    [SerializeField]
    private TMP_Text display1, display2;

    private Dictionary<ulong, FloatWindow> ping;

    public override void OnNetworkSpawn() {
        if (!IsServer) {
            display1.gameObject.SetActive(false);
            display2.gameObject.SetActive(false);
        }
        else {
            ping = new() {
                { 1, new (30) },
                { 2, new (30) },
            };
        }
    }

    private void FixedUpdate() {
        if (IsSpawned && IsServer) {
            SendPacketRpc(NetworkManager.ServerTime.TimeAsFloat);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SendPacketRpc(float sendTime) {
        ReceivePacketRpc(sendTime, NetworkManager.LocalClientId);
    }

    [Rpc(SendTo.Server)]
    private void ReceivePacketRpc(float sendTime, ulong clientId) {
        ping[clientId].Push((NetworkManager.ServerTime - sendTime).TimeAsFloat);

        display1.text = (ping[1].Average() * 1000).ToString("#####");
        display2.text = (ping[2].Average() * 1000).ToString("#####");
    }
}