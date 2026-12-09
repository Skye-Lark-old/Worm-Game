using System;
using CreatureParts;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using Unity.Cinemachine;
using UnityEngine;

namespace Player.PlayerStates
{
    public class PlayerAliveInGameState : PredictedStateNode<PlayerAliveInGameState.Input, PlayerAliveInGameState.State>
    {
        //these could be further split into individual states if necessary
        public enum WormMovementState
        {
            Idle,
            Attacking,
            InAttackCooldown,
            Jumping,
            Moving
        }

        #region Events
        
        public event Action OnWormHeadbutLaunch;
        public event Action OnWormHeadbutCharge;
        public event Action OnWormJump;
        public event Action OnWormMoveForwardStart;
        public event Action OnWormMoveForwardEnd;

        #endregion
        
        public WormMovementState wormMovementState = WormMovementState.Idle;
        
        private Player player;
        private WormForwardMovement wormForwardMovement;
        
        public struct Input : IPredictedData
        {
            public Vector3 LookForward;
            public void Dispose() {}
        }
        
        public struct State : IPredictedData<State>
        {
            public WormMovementState WormMovementState;
            public float AttackTimer;
            public void Dispose() {}
        }
        
        #region built in methods

        public void Start()
        {
            player = GetComponent<Player>();
            wormForwardMovement = player.GetComponent<WormForwardMovement>();
        }

        public override void Enter()
        {
            player.playerSpawning.SpawnWorm(player.spawnPosition, player.spawnRotation);
            player.playerSpawning.SetWormInGameScene();

            if (player.thirdPersonCamera != null)
            {
                player.thirdPersonCamera.GetComponent<CinemachineBrain>().enabled = true;
            }

            if (player.playerSpawning.deathScreenUI != null)
            {
                player.playerSpawning.deathScreenUI.DisableDeathUI();
            }
            
            player.currentState.Health = GameParameters.DefaultPlayerHealth;
            currentState.WormMovementState = WormMovementState.Idle;
            currentState.AttackTimer = 0f;
        }

        protected override void UpdateInput(ref Input input)
        {
            if (player.thirdPersonCamera != null) input.LookForward = player.thirdPersonCamera.transform.forward;
        }
        
        protected override void Simulate(Input input, ref State state, float delta) { } //required by input

        protected override void StateSimulate(in Input input, ref State state, float delta)
        {
            player.currentState.Health = Mathf.Min(player.currentState.Health + GameParameters.PlayerHealthRegen, player.maxPlayerHealth);
            
            player.SetWormGrounding();
            
            if (wormMovementState == WormMovementState.Attacking)
            {
                Attack(ref state, delta);
            }
            else if (wormMovementState == WormMovementState.InAttackCooldown)
            {
                AttackCooldown(ref state, delta);
            }
            else if (wormMovementState == WormMovementState.Jumping)
            {
                Jump();
            }
            else if (wormMovementState == WormMovementState.Moving)
            {
                MoveForward(input, delta);
            }
            
            state.WormMovementState = wormMovementState;
            
            base.StateSimulate(input, ref state, delta);
        }
        
        public override void Exit()
        {
            
        }
        
        #endregion
        
        #region Public Methods
        
        public void StartAttack()
        {
            if (!player.IsWormGrounded || wormMovementState == WormMovementState.Attacking || wormMovementState == WormMovementState.InAttackCooldown) return;

            wormMovementState = WormMovementState.Attacking;
            currentState.AttackTimer = GameParameters.WormHeadbutTime;
            OnWormHeadbutCharge?.Invoke();
        }
        
        public void StartJump()
        {
            if (!player.IsWormGrounded || wormMovementState == WormMovementState.Attacking || wormMovementState == WormMovementState.InAttackCooldown) return;

            wormMovementState = WormMovementState.Jumping;
            
            OnWormJump?.Invoke();
        }
        
        public void StartWormMoving()
        {
            if (currentState.WormMovementState == WormMovementState.Idle)
            {
                wormMovementState = WormMovementState.Moving;
            }

            OnWormMoveForwardStart?.Invoke();
        }
        
        public void StopWormMoving()
        {
            if (currentState.WormMovementState == WormMovementState.Moving)
            {
                wormMovementState = WormMovementState.Idle;
            }
            OnWormMoveForwardEnd?.Invoke();
        }
        
        #endregion

        #region Private Methods

        private void Attack(ref State state, float delta)
        {
            player.wormHeadBut.ReadyHeadbut();
            state.AttackTimer -= delta;
            if (state.AttackTimer <= 0f)
            {
                wormMovementState = WormMovementState.InAttackCooldown;
                state.AttackTimer = GameParameters.WormHeadButCoolDown;
                player.wormHeadBut.EndHeadBut();
                OnWormHeadbutLaunch?.Invoke();
            }
        }

        private void AttackCooldown(ref State state, float delta)
        {
            player.wormHeadBut.WormheadbutCoolDown();
            state.AttackTimer -= delta;
            if (state.AttackTimer <= 0f) wormMovementState = WormMovementState.Idle;
        }
        
        private void Jump()
        {
            player.wormJump.Jump();
            
            foreach (var part in player.attachedWormParts)
            {
                part.GetComponent<CreaturePart>().Jump();
            }

            wormMovementState = WormMovementState.Idle; //can only jump once
        }
        
        private void MoveForward(Input input, float delta)
        {
            wormForwardMovement.TickDelta = delta;
            wormForwardMovement.lookDirection = input.LookForward;
            
            wormForwardMovement.MoveHead();
            wormForwardMovement.MoveWormBody();

            foreach (var part in player.attachedWormParts)
            {
                part.GetComponent<CreaturePart>().MoveForward();
            }
        }
        
        #endregion
    }
}
