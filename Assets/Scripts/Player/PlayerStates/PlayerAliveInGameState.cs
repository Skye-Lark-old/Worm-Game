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

        #region Events
        
        public event Action OnWormHeadbutLaunch;
        public event Action OnWormHeadbutCharge;
        public event Action OnWormJump;
        public event Action OnWormMoveForwardStart;
        public event Action OnWormMoveForwardEnd;

        #endregion
        
        public bool IsAttacking => currentState.AttackChargeTimer > 0f || currentState.AttackCooldownTimer > 0f;

        private Input pendingInput;
        private Player player;
        private WormForwardMovement wormForwardMovement;
        
        public struct Input : IPredictedData
        {
            public Vector3 LookForward;
            public bool MoveForward;
            public bool Attack;
            public bool Jump;
            public void Dispose() {}
        }
        
        public struct State : IPredictedData<State>
        {
            public float AttackChargeTimer;
            public float AttackCooldownTimer;
            public float MovementPhase;
            public bool WasMoving;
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
            player.playerSpawning.SpawnWormInGame();

            if (player.thirdPersonCamera != null)
            {
                player.thirdPersonCamera.GetComponent<CinemachineBrain>().enabled = true;
            }

            if (player.playerSpawning.deathScreenUI != null)
            {
                player.playerSpawning.deathScreenUI.DisableDeathUI();
            }
            
            player.currentState.Health = GameParameters.DefaultPlayerHealth;
            currentState.AttackChargeTimer = 0f;
        }

        protected override void UpdateInput(ref Input input)
        {
            input.MoveForward = pendingInput.MoveForward;
            input.Attack |= pendingInput.Attack;        
            input.Jump |= pendingInput.Jump;
            pendingInput.Attack = pendingInput.Jump = false;
            
            if (player.thirdPersonCamera != null)
            {
                input.LookForward = player.thirdPersonCamera.transform.forward;
            }
        }
        
        protected override void Simulate(Input input, ref State state, float delta) { } //required by input

        protected override void StateSimulate(in Input input, ref State state, float delta)
        {
            wormForwardMovement.TickDelta = delta;
            wormForwardMovement.lookDirection = input.LookForward;
            wormForwardMovement.movementPhase = state.MovementPhase;
            
            player.currentState.Health = Mathf.Min(player.currentState.Health + GameParameters.PlayerHealthRegen, player.maxPlayerHealth);
            player.SetWormGrounding(delta);
            
            if (state.AttackChargeTimer > 0f || (input.Attack && player.IsWormGrounded))
            {
                Attack(ref state, delta);
            }
            else if (state.AttackCooldownTimer > 0f)
            {
                AttackCooldown(ref state, delta);
            }
            else if (input.Jump && player.IsWormGrounded)
            {
                Jump();
            }
            else if (input.MoveForward)
            {
                MoveForward(input, delta);
            }
            
            if (input.MoveForward != state.WasMoving) //this needs to be stored in state so the events can be fired for all players
            {
                state.WasMoving = input.MoveForward;
                if (input.MoveForward) OnWormMoveForwardStart?.Invoke();
                else OnWormMoveForwardEnd?.Invoke();
            }
            
            state.MovementPhase = wormForwardMovement.movementPhase;
            base.StateSimulate(input, ref state, delta);
        }
        
        public override void Exit()
        {
            
        }
        
        #endregion
        
        #region Public Methods
        
        public void StartWormMoving() => pendingInput.MoveForward = true;
        public void StopWormMoving()  => pendingInput.MoveForward = false;
        public void StartAttack()     => pendingInput.Attack = true;
        public void StartJump()       => pendingInput.Jump = true;

        
        #endregion

        #region Private Methods

        private void Attack(ref State state, float delta)
        {
            if (state.AttackChargeTimer <= 0f)
            {
                state.AttackChargeTimer = GameParameters.WormHeadbutTime;
                OnWormHeadbutCharge?.Invoke();
            }
            
            player.wormHeadBut.ReadyHeadbut();
            state.AttackChargeTimer -= delta;
            if (state.AttackChargeTimer <= 0f)
            {
                state.AttackCooldownTimer = GameParameters.WormHeadButCoolDown;
                player.wormHeadBut.EndHeadBut();
                OnWormHeadbutLaunch?.Invoke(); 
            }
        }

        private void AttackCooldown(ref State state, float delta)
        {
            player.wormHeadBut.WormheadbutCoolDown();
            state.AttackCooldownTimer -= delta;
        }
        
        private void Jump()
        {
            player.wormJump.Jump();
            
            foreach (var part in player.attachedWormParts)
            {
                part.GetComponent<CreaturePart>().Jump();
            }
            
            OnWormJump?.Invoke();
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
