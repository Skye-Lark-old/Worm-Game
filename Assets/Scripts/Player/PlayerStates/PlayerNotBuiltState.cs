using GameLoop;
using PurrNet.Pooling;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Player.PlayerStates
{
    public class PlayerNotBuiltState : PredictedStateNode<PlayerNotBuiltState.State>
    {
        [SerializeField] private Player player;

        private bool isWiredLocally;
        
        public struct State : IPredictedData<State>
        {
            public DisposableList<PredictedObjectID> SegmentIds;
            public bool IsWormReady;
            public bool IsWormCreated;

            public void Dispose()
            {
                SegmentIds.Dispose();
            }
        }

        public override void Enter()
        {
            player = GetComponentInParent<Player>();
            currentState.IsWormReady = false;
        }
        
        protected override State GetInitialState() => new State
        {
            SegmentIds = DisposableList<PredictedObjectID>.Create()
        };

        protected override void Simulate(ref State state, float delta)
        {
            if (isWiredLocally || !currentState.IsWormCreated) return;
            
            if (player == null) player = GetComponentInParent<Player>();
            
            if (player.wormConstructor.TryWireWorm(state.SegmentIds)) //wiring needs to also happen on the clients version of this worm
            {
                player.wormHeadBut.CacheParts();
                player.playerSpawning.OnWormWired();
                isWiredLocally = true;
            }
        }

        protected override void StateSimulate(ref State state, float delta)
        {
            if (!state.IsWormCreated) state.IsWormCreated = player.wormConstructor.CreateWormSegments(currentState.SegmentIds);
            
            if (!isWiredLocally) return;
            
            SetNextState();
        }
        
        public override void Exit()
        {
            
        }

        private void SetNextState()
        {
            if (SceneManager.GetActiveScene().name == "GameLobbyScene")
            {
                player.stateMachine.SetState(player.playerInLobbyState);
            }
            else if ((SceneManager.GetActiveScene().name == "PartSelectionScene") || (SceneManager.GetActiveScene().name == "CreatureBuildingScene" || (SceneManager.GetActiveScene().name == "GameEndScene")))
            {
                player.stateMachine.SetState(player.playerStaticState);
            }
            else if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                player.stateMachine.SetState(player.playerAliveInGameState);
            }
            else
            {
                player.stateMachine.SetState(player.emptyState);
            }
        }
    }
}
