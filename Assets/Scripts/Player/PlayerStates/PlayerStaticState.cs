using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class PlayerStaticState : PredictedStateNode<PlayerStaticState.State>
    {
        //This state is primarily used for creature builder, though is reused for the part selection and end screen scenes since we do not care about the worm object in those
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
