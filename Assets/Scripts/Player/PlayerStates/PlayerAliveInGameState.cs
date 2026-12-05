using System;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class PlayerAliveInGameState : PredictedStateNode<PlayerAliveInGameState.Input, PlayerAliveInGameState.State>
    {
        public event Action OnWormHeadbutLaunch;
        
        [SerializeField] private Player player;
        
        public bool wantsMove = false;
        public bool wantsJump = false;
        public bool wantsAttack = false;
        public float currentPlayerHealth;
        
        private WormForwardMovement wormForwardMovement;
        
        
        public struct Input : IPredictedData
        {
            public bool moveForward, jump, attack;
            public Vector3 lookForward;
            public float health;
            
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
            //set up player, refactor from playerSpawning?
        }

        protected override void UpdateInput(ref Input input)
        {
            input.moveForward = wantsMove;
            input.jump   |= wantsJump;    wantsJump = false;
            input.attack |= wantsAttack;  wantsAttack = false;
            input.health = currentPlayerHealth;
            
            if (player.thirdPersonCamera != null) input.lookForward = player.thirdPersonCamera.transform.forward;
        }
        
        protected override void Simulate(Input input, ref State state, float delta) { } //required by input

        protected override void StateSimulate(in Input input, ref State state, float delta)
        {
            if (!player.wormWired) return;

            player.inSimulate = true;

            wormForwardMovement.TickDelta = delta;
            wormForwardMovement.movementPhase = state.MovementPhase;
            
            player.SetWormGrounding();
            
            if (player.IsWormAttacking)
            {
                player.wormHeadBut.ReadyHeadbut();
                player.attackTimer -= delta;
                if (player.attackTimer <= 0f)
                {
                    player.CurrentState = WormState.AttackCooldown;
                    player.attackTimer = GameParameters.WormHeadButCoolDown;
                    player.wormHeadBut.EndHeadBut();
                    OnWormHeadbutLaunch?.Invoke();
                }
            }
            else if (player.IsWormInAttackCooldown)
            {
                player.wormHeadBut.WormheadbutCoolDown();
                player.attackTimer -= delta;
                if (player.attackTimer <= 0f) player.CurrentState = WormState.Idle;
            }

            if (player.CurrentState != WormState.Dead)
            {
                if (input.attack) player.Attack();
                if (input.jump) player.Jump();
                if (input.moveForward && player.CurrentState == WormState.Idle) player.StartWormMoving();
                else if (!input.moveForward && player.CurrentState == WormState.Moving) player.StopWormMoving();
                if (input.moveForward) player.MoveForward();
            }

            state.MovementPhase = wormForwardMovement.movementPhase;

            player.inSimulate = false;
            base.StateSimulate(input, ref state, delta);
        }
        
        public override void Exit()
        {
            
        }
        
    }
}
