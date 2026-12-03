using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class NetworkPingDisplay : NetworkBehaviour
{
    [SerializeField]
    private TMP_Text display;

    private void Update() {
        if (IsSpawned) {
            // SendPacketRpc(Time.time, NetworkManager.LocalClientId);

            NetworkTime ping = NetworkManager.LocalTime - NetworkManager.ServerTime;
            display.text = (ping.Time * 1000).ToString("#####");
        }
    }

    [Rpc(SendTo.Server)]
    private void SendPacketRpc(float sendTime, ulong clientId) {
        ReceivePacketRpc(sendTime, clientId);
    }

    [Rpc(SendTo.Everyone)]
    private void ReceivePacketRpc(float sendTime, ulong clientId) {
        if (NetworkManager.LocalClientId == clientId) {
            display.text = TimeSpan.FromSeconds(Time.time - sendTime).Milliseconds.ToString();
        }
    }
}