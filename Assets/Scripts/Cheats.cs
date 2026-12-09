using Player;
using Player.PlayerStates;
using UnityEngine;

public class Cheats : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.K))
        {
            LocalPlayer.Instance.SwitchToState(LocalPlayer.Instance.playerDeadInGameState);
        }
    }
}
