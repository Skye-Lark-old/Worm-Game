using System;
using CreatureParts;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;
using UnityEngine.Serialization;
using WormLeague;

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
        
        public event Action OnWormHeadbutLaunch;
        
        public bool movePressed = false;
        public bool jumpPressed = false;
        public bool attackPressed = false;
        
        public float currentPlayerHealth;
        
        public WormMovementState wormMovementState = WormMovementState.Idle;

        public PlayerGraphics playerGraphics;
        
        private Player player;
        private WormForwardMovement wormForwardMovement;
        
        
        public struct Input : IPredictedData
        {
            public bool moveForward;
            public bool jump;
            public bool attack;
            public Vector3 LookForward;
            public float Health;
            public void Dispose() {}
        }
        
        public struct State : IPredictedData<State>
        {
            public float MovementPhase;
            public WormMovementState WormMovementState;
            public float AttackTimer;
            public void Dispose() {}
        }

        public void Start()
        {
            player = GetComponent<Player>();
            playerGraphics = GetComponent<PlayerGraphics>();
            wormForwardMovement = player.GetComponent<WormForwardMovement>();
        }

        public override void Enter()
        {
            SpawnWorm(player.spawnPosition, player.spawnRotation);
            player.playerSpawning.SetWormInGameScene();
            currentState.WormMovementState = WormMovementState.Idle;
            currentState.AttackTimer = 0f;
        }

        protected override void UpdateInput(ref Input input)
        {
            input.moveForward = movePressed;
            input.jump   |= jumpPressed;    jumpPressed = false;
            input.attack |= attackPressed;  attackPressed = false;
            input.Health = currentPlayerHealth;
            
            if (player.thirdPersonCamera != null) input.LookForward = player.thirdPersonCamera.transform.forward;
        }
        
        protected override void Simulate(Input input, ref State state, float delta) { } //required by input

        protected override void StateSimulate(in Input input, ref State state, float delta)
        {
            currentPlayerHealth += GameParameters.PlayerHealthRegen;
            currentPlayerHealth = Mathf.Clamp(input.Health, 0f, player.maxPlayerHealth);

            wormMovementState = state.WormMovementState;

            wormForwardMovement.TickDelta = delta;
            wormForwardMovement.lookDirection = input.LookForward;
            
            player.SetWormGrounding();
            
            if (wormMovementState == WormMovementState.Attacking)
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
            else if (wormMovementState == WormMovementState.InAttackCooldown)
            {
                player.wormHeadBut.WormheadbutCoolDown();
                state.AttackTimer -= delta;
                if (state.AttackTimer <= 0f) wormMovementState = WormMovementState.Idle;
            }
            
            if (input.attack) TryAttack(ref state);
            if (input.jump) Jump();
            
            float phaseIn = state.MovementPhase;
            Debug.Log($"[Phase] in={phaseIn:F3} out={wormForwardMovement.movementPhase:F3} move={input.moveForward} player={player.owner}");
            
            state.WormMovementState = wormMovementState;
            if (wormMovementState == WormMovementState.Moving) MoveForward();
            base.StateSimulate(input, ref state, delta);
        }
        
        public override void Exit()
        {
            
        }
        
        public void Attack() => attackPressed = true;
        
        public void TryAttack(ref State state)
        {
            if (!player.IsWormGrounded ||
                wormMovementState == WormMovementState.Attacking ||
                wormMovementState == WormMovementState.InAttackCooldown) return;

            wormMovementState = WormMovementState.Attacking;
            state.AttackTimer = GameParameters.WormHeadbutTime;
            //player.OnWormHeadbutCharge?.Invoke();
        }
        
        public void Jump()
        {
            if (!player.IsWormGrounded || wormMovementState == WormMovementState.Attacking || wormMovementState == WormMovementState.InAttackCooldown) return;
            
            player.wormJump.Jump();
            
            foreach (var part in player.attachedWormParts)
            {
                part.GetComponent<CreaturePart>().Jump();
            }
            
            //OnWormJump?.Invoke();
        }
        
        public void StartWormMoving()
        {
            if (currentState.WormMovementState == WormMovementState.Idle)
            {
                wormMovementState = WormMovementState.Moving;
            }

            //player.OnWormMoveForwardStart?.Invoke();
        }
        
        public void StopWormMoving()
        {
            if (currentState.WormMovementState == WormMovementState.Moving)
            {
                wormMovementState = WormMovementState.Idle;
            }
            //OnWormMoveForwardEnd?.Invoke();
        }
        
        public void MoveForward()
        {
            if (wormMovementState == WormMovementState.Jumping || wormMovementState == WormMovementState.Attacking || wormMovementState == WormMovementState.InAttackCooldown) return;
            
            wormForwardMovement.MoveHead();
            wormForwardMovement.MoveWormBody();

            foreach (var part in player.attachedWormParts)
            {
                part.GetComponent<CreaturePart>().MoveForward();
            }
        }
        
        public void DamagePlayer(Collision other, GameObject hitGameObject)
        {
            if (!isOwner) return;

            if (player.IsInvincible) return;

            if (GameParameters.IsInvincibleInGame) return;
            
            if (other.transform.IsChildOf(transform)) return;
            
            float collisionForce = other.impulse.magnitude;

            if (hitGameObject.GetComponent<WormHead>() != null)
            {
                if ((wormMovementState == PlayerAliveInGameState.WormMovementState.Attacking || wormMovementState == PlayerAliveInGameState.WormMovementState.InAttackCooldown))
                {
                    collisionForce *= GameParameters.HeadbutDamageReductionOnHead;

                    if (other.gameObject.TryGetComponent(out Ball ball))
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        //OnWormHeadbutHitBall?.Invoke(other.GetContact(0).point);
                    }
                    else if (other.gameObject.TryGetComponent(out ShellPart shellPart) && shellPart.ParentPlayer != this)
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        //OnWormHeadbutHitShell?.Invoke();
                    }
                    else if (other.gameObject.TryGetComponent(out CreaturePart creaturePart) && creaturePart.ParentPlayer != this)
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        //OnWormHeadbutHitPlayer?.Invoke();
                    }
                    else
                    {
                        //OnWormHeadbutHitOther?.Invoke();
                    }
                }
                else
                {
                    collisionForce *= GameParameters.HeadDamageMultiplier;
                }
            }
            if (other.gameObject.GetComponent<ShellPart>() != null)
            {
                collisionForce *= GameParameters.ShellDamageReduction;
            }
            Vector3 contactPoint = other.GetContact(0).point;
            Vector3 hitDirection = other.impulse.normalized;

            if (other.gameObject.GetComponent<SpikePart>() != null)
            {
                if (collisionForce > GameParameters.MinSpikeCollisionForceToDamage)
                {
                    float damage = collisionForce * GameParameters.SpikeForceToDamageMultiplier;
                    player.TakeDamage(new HitInfo { Damage = damage, ContactPoint = contactPoint });
                }
            }
            if (other.gameObject.GetComponent<FiredProjectile>() != null)
            {
                if (other.gameObject.GetComponent<FiredProjectile>().firingPlayer == gameObject) return;
                
                if (collisionForce > GameParameters.MinProjectileCollisionForceToDamage)
                {
                    float damage = collisionForce * GameParameters.ProjectileForceToDamageMultiplier;
                    player.TakeDamage(new HitInfo { Damage = damage, ContactPoint = contactPoint });
                }
            }
            else if (collisionForce > GameParameters.MinBluntCollisionForceToDamage)
            {
                Debug.Log($"Blunt collision between {hitGameObject.name} and {other.gameObject.name} with force: {collisionForce}", other.gameObject);
                float damage = collisionForce * GameParameters.BluntForceToDamageMultiplier;
                if (LocalPlayer.Instance == this) player.TakeDamage(new HitInfo { Damage = damage, ContactPoint = contactPoint });
            }

            if (isOwner)
            {
                if (currentPlayerHealth < 0)
                {
                    player.playerDeadInGameState.OnPlayerDeath();
                }
            } 
        }

        public void SpawnWorm(Vector3 respawnPosition, Quaternion respawnRotation)
        {
            player.playerSpawning.TeleportWorm(respawnPosition, respawnRotation);
            EnableParts();
            GetComponent<WormPhysics>().ToggleWormCollisions(true);
            GetComponent<WormPhysics>().ToggleWormKinematics(false);
        }

        private void EnableParts()
        {
            player.playerSpawning.EnableWormVisually();
            EnablePartForRespawn(player.wormHead.gameObject);
            
            foreach (Transform bodySegment in player.wormBodySegments)
                EnablePartForRespawn(bodySegment.gameObject);
            
            foreach (GameObject attachedPart in player.attachedWormParts)
                EnablePartForRespawn(attachedPart.gameObject);
        }
        
        public void EnablePartForRespawn(GameObject part)
        {
            part.SetActive(true);
            
            MeshRenderer meshrenderer = part.GetComponent<MeshRenderer>();
            Collider collider = part.GetComponent<Collider>();
            CreaturePart creaturePart = part.GetComponent<CreaturePart>();
            CreatureBodySegment creatureBodySegment = part.GetComponent<CreatureBodySegment>();
            AttachablePart attachablePart = part.GetComponent<AttachablePart>();

            if (meshrenderer != null)
            {
                meshrenderer.enabled = true;
            }

            if (collider != null)
            {
                collider.enabled = true;
            }

            if (creaturePart != null)
            {
                creaturePart.enabled = true;
            }
            
            if (creatureBodySegment != null)
            {
                creatureBodySegment.visualBodySegment.SetActive(true);
            }
            
            if (attachablePart != null)
            {
                for (int i = 0; i < part.transform.childCount; i++)
                {
                    GameObject childGameobject = part.transform.GetChild(i).gameObject;
                    if (childGameobject.GetComponent<MeshRenderer>() != null)
                    {
                        childGameobject.GetComponent<MeshRenderer>().enabled = true;
                    }
                    if (childGameobject.GetComponent<Collider>() != null)
                    {
                        childGameobject.GetComponent<Collider>().enabled = true;
                    }
                }
            }
        }
    }
}
