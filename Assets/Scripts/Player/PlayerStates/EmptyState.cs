using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class EmptyState : PredictedStateNode<EmptyState.State>
    {
        [SerializeField] private Player player;
        
        public struct State : IPredictedData<State>
        {
            public void Dispose() {}
        }

        public override void Enter()
        {
            
        }

        protected override void StateSimulate(ref State state, float delta)
        {
            
        }
        
        public override void Exit()
        {
            
        }
    }
}
