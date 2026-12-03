using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class NetworkScoreDisplay : NetworkBehaviour
{
    [SerializeField]
    private TMP_Text scoreADisplay, scoreBDisplay;

    private void Start() {
        NetworkReferee referee = NetworkReferee.instance;
        referee.scoreA.OnValueChanged += UpdateScoreADisplay;
        referee.scoreB.OnValueChanged += UpdateScoreBDisplay;
    }

    private void UpdateScoreADisplay(int oldScore, int newScore) {
        scoreADisplay.text = newScore.ToString();
    }

    private void UpdateScoreBDisplay(int oldScore, int newScore) {
        scoreBDisplay.text = newScore.ToString();
    }
}