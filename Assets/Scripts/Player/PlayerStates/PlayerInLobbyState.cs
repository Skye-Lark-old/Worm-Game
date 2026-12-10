using Player.PlayerMovement;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class PlayerInLobbyState : PredictedStateNode<PlayerInLobbyState.Input, PlayerInLobbyState.State>
    {
        [SerializeField] private Player player;
        
        private WormForwardMovement wormForwardMovement;
        private bool hasTarget;
        private Vector3 target;
        
        public struct Input : IPredictedData
        {
            public bool HasTarget;
            public Vector3 Target;
            
            public void Dispose() {}
        }
        
        public struct State : IPredictedData<State>
        {
            public float MovementPhase;
            public void Dispose() {}
        }

        public void Start()
        {
            wormForwardMovement = player.GetComponent<WormForwardMovement>();
        }

        public override void Enter()
        {
            player.ResetPlayer();
            player.playerSpawning.SpawnPlayerInLobbyScene();
        }

        protected override void UpdateInput(ref Input input)
        {
            input.HasTarget = hasTarget;
            input.Target = target;
        }
        
        protected override void Simulate(Input input, ref State state, float delta) { } //required by input

        protected override void StateSimulate(in Input input, ref State state, float delta)
        {
            if (!input.HasTarget) return;

            if (wormForwardMovement == null)
            {
                wormForwardMovement = player.GetComponent<WormForwardMovement>();
            }

            wormForwardMovement.tickDelta = delta;
            wormForwardMovement.movementPhase = state.MovementPhase;
            
            player.SetWormGrounding(delta);
            wormForwardMovement.MoveHeadTowardsPosition(input.Target);
            wormForwardMovement.MoveWormBody();
            
            state.MovementPhase = wormForwardMovement.movementPhase;
            
            base.StateSimulate(input, ref state, delta);
        }
        
        public override void Exit()
        {
            
        }

        public void SetLobbyMoveTarget(Vector3 position)
        {
            hasTarget = true; target = position; 
        }

        public void ClearLobbyMoveTarget()
        {
            hasTarget = false;
        }
    }
}
