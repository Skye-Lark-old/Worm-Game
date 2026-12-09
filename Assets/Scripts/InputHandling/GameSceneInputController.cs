using Player.PlayerStates;
using UnityEngine;

namespace InputHandling
{
    public class GameSceneInputController : IInputController
    {
        public void HandleUpdate()
        {
            if (Input.GetKeyDown(KeyCode.W))
                Player.LocalPlayer.Instance?.GetComponent<PlayerAliveInGameState>().StartWormMoving();
        
            if (Input.GetKeyUp(KeyCode.W))
                Player.LocalPlayer.Instance?.GetComponent<PlayerAliveInGameState>().StopWormMoving();
        
            if (Input.GetKeyDown(KeyCode.Space))
                Player.LocalPlayer.Instance?.GetComponent<PlayerAliveInGameState>().StartJump();
            
            if (Input.GetKeyDown(KeyCode.Mouse0))
                Player.LocalPlayer.Instance?.GetComponent<PlayerAliveInGameState>().StartAttack();
        }
        
        public void HandleFixedUpdate()
        {
            if (Input.GetKey(KeyCode.W))
                Player.LocalPlayer.Instance?.GetComponent<PlayerAliveInGameState>().StartWormMoving();
        }
    }
}