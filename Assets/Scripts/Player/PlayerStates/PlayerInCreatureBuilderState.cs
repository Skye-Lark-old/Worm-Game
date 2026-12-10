using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class PlayerInCreatureBuilderState : PredictedStateNode<PlayerInCreatureBuilderState.State>
    {
        //This state is primarily used for creature builder
        [SerializeField] private Player player;
        
        public struct State : IPredictedData<State>
        {
            public void Dispose() {}
        }

        public override void Enter()
        {
            StartCoroutine(player.playerSpawning.SetWormInCreatureBuilderScene());
        }

        protected override void StateSimulate(ref State state, float delta)
        {
            
        }
        
        public override void Exit()
        {
            
        }
    }
}
