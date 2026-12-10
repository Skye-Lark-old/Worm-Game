using System;
using System.Collections.Generic;
using CreatureParts;
using GameLoop;
using multiplayer;
using Player.PlayerMovement;
using Player.PlayerStates;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using WormLeague;

namespace Player
{
    public class Player : PredictedIdentity<Player.Input, Player.State>
    {
        #region Events
        
        public event Action<Vector3> OnTakeDamage;
        public event Action<Vector3> OnWormHeadbutHitBall;
        
        public event Action OnWormHeadbutHitPlayer;
        
        public event Action OnWormHeadbutHitShell;
        public event Action OnWormHeadbutHitOther;
        
        #endregion
        
        #region Public Properties
        [Header("Public Properties")]
        public bool IsWormGrounded { get; set; }
        public bool IsWormGroundedBySegments { get; set; }
        public float MaxVelocity { get; set; }
        
        public bool IsInvincible { get; set; }
        
        #endregion
        
        #region public variables
        
        public string playerName = "";

        public PlayerID playerID;
        public PlayerRegister.PlayerData RegisterData => PlayerRegister.Players[playerID];
        
        public readonly List<CreaturePart> SegmentParts = new();
        public List<Transform> wormBodySegments = new();
        public List<GameObject> attachedWormParts;
        public List<GameObject> wormPartsInInventory;

        public GameObject headPrefab;

        public GameObject thirdPersonCamera;
        public GameObject wormSegmentPrefab;
        public Transform wormHead;
        public Transform wormVisualHead;

        public WormConstructor wormConstructor;
        public PlayerSpawning playerSpawning;
        public WormForwardMovement wormForwardMovement;
        public WormJump wormJump;
        public WormHeadBut wormHeadBut;
        public PlayerGraphics playerGraphics;
        
        public GameObject wormHeadCopy;
        
        public float maxPlayerHealth = GameParameters.DefaultPlayerHealth;
        public readonly int WormSegmentCount = GameParameters.WormSegmentCount;
        public readonly float MaxPartDistance = GameParameters.SegmentMaxPartDistance;
        
        public PredictedStateMachine stateMachine;
        [SerializeField] public PlayerNotBuiltState playerNotBuiltState;
        [SerializeField] public PlayerInLobbyState playerInLobbyState;
        [FormerlySerializedAs("playerStaticState")] [SerializeField] public PlayerInCreatureBuilderState playerInCreatureBuilderState;
        [SerializeField] public PlayerAliveInGameState playerAliveInGameState;
        [SerializeField] public PlayerDeadInGameState playerDeadInGameState;
        [SerializeField] public EmptyState emptyState;
        
        #endregion
        
        #region private variables
        
        private Transform headGraphics;
        
        private float pendingDamage;
        
        #endregion
    
        #region Built-In Methods

        protected override void LateAwake()
        {
            wormConstructor = GetComponent<WormConstructor>();
            playerSpawning = GetComponent<PlayerSpawning>();
            wormForwardMovement = GetComponent<WormForwardMovement>();
            wormJump = GetComponent<WormJump>();
            wormHeadBut = GetComponent<WormHeadBut>();
            playerGraphics = GetComponent<PlayerGraphics>();
            
            SwitchToState(playerNotBuiltState);

            if (owner != null) playerID = owner.Value;

            if (isServer && PlayerRegister.Players != null && !PlayerRegister.Players.ContainsKey(playerID))
                PlayerRegister.RegisterClient(playerID, true, true);
            
            IsWormGrounded = false;
            MaxVelocity = GameParameters.WormMaxVelocity;

            if (owner == predictionManager.localPlayer)
                LocalPlayer.Register(this);
        }
        
        private void LateUpdate()
        {
            if (stateMachine.currentStateNode is PlayerAliveInGameState && thirdPersonCamera != null) RotateVisualHead();
        }
        
        #endregion
        
        #region Purrdiction
        public struct State : IPredictedData<State>
        {
            public float Health;
            public void Dispose() { }
        }
        
        public struct Input : IPredictedData
        {
            public float Damage;
            public void Dispose() { }
        }
        
        protected override State GetInitialState() => new State
        {
            Health = GameParameters.DefaultPlayerHealth
        };
        
        protected override void UpdateInput(ref Input input)
        {
            input.Damage += pendingDamage;
            pendingDamage = 0f;
        }
        
        protected override void Simulate(Input input, ref State state, float delta)
        {
            if (!IsInvincible) state.Health -= input.Damage;
            
            if (stateMachine.currentStateNode is PlayerAliveInGameState)
                state.Health = Mathf.Min(state.Health + GameParameters.PlayerHealthRegen, maxPlayerHealth);

            if (stateMachine.currentStateNode is PlayerDeadInGameState && playerDeadInGameState.RespawnReady)
                state.Health = maxPlayerHealth;
            
            if (SceneManager.GetActiveScene().name == "GameLobbyScene")
            {
                SwitchToState(playerInLobbyState);
            }
            else if (SceneManager.GetActiveScene().name == "CreatureBuilderScene")
            {
                SwitchToState(playerInCreatureBuilderState);
            }
            else if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                if (state.Health <= 0 && !IsInvincible)
                {
                    SwitchToState(playerDeadInGameState);
                }
                else
                {
                    SwitchToState(playerAliveInGameState);
                }
            }
            else
            {
                SwitchToState(emptyState);
            }
        }
        
        #endregion

        #region Public Methods
        
        public void DamagePlayer(Collision other, GameObject hitGameObject)
        {
            if (!isOwner || IsInvincible || !(stateMachine.currentStateNode is PlayerAliveInGameState) ||other.transform.IsChildOf(transform)) return;
            
            float collisionForce = other.impulse.magnitude;
            float damage = 0;

            if (hitGameObject.GetComponent<WormHead>() != null)
            {
                if (playerAliveInGameState.IsAttacking)
                {
                    collisionForce *= GameParameters.HeadbutDamageReductionOnHead;

                    if (other.gameObject.TryGetComponent(out Ball ball))
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        OnWormHeadbutHitBall?.Invoke(other.GetContact(0).point);
                    }
                    else if (other.gameObject.TryGetComponent(out ShellPart shellPart) && shellPart.ParentPlayer != this)
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        OnWormHeadbutHitShell?.Invoke();
                    }
                    else if (other.gameObject.TryGetComponent(out CreaturePart creaturePart) && creaturePart.ParentPlayer != this)
                    {
                        playerGraphics.ApplyHeadbuttScreenShake(other.impulse);
                        OnWormHeadbutHitPlayer?.Invoke();
                    }
                    else
                    {
                        OnWormHeadbutHitOther?.Invoke();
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

            if (other.gameObject.GetComponent<SpikePart>() != null)
            {
                if (collisionForce > GameParameters.MinSpikeCollisionForceToDamage)
                {
                    damage = collisionForce * GameParameters.SpikeForceToDamageMultiplier;
                }
            }
            if (other.gameObject.GetComponent<FiredProjectile>() != null)
            {
                if (other.gameObject.GetComponent<FiredProjectile>().firingPlayer == gameObject) return;
                
                if (collisionForce > GameParameters.MinProjectileCollisionForceToDamage)
                {
                    damage = collisionForce * GameParameters.ProjectileForceToDamageMultiplier;
                }
            }
            else if (collisionForce > GameParameters.MinBluntCollisionForceToDamage)
            {
                damage = collisionForce * GameParameters.BluntForceToDamageMultiplier;
            }

            if (damage > 0)
            {
                TakeDamage(damage);
                OnTakeDamage?.Invoke(other.GetContact(0).point);
            }
        }
        
        public void TakeDamage(float amount) => pendingDamage += amount;
        
        public void SwitchToState(IPredictedStateNodeBase node)
        {
            var currentStateNode = stateMachine.currentStateNode;
            if (currentStateNode == null || currentStateNode is PlayerNotBuiltState) return;
            if (currentStateNode != node) stateMachine.SetState(node);
        }
        
        public void SetPlayerNameFromLobby(string username, PlayerID playerID)
        {
            if (playerID == owner)
            {
                playerName = username;
            }
        } 
        
        public void ResetPlayer()
        {
            foreach (GameObject part in attachedWormParts)
            {
                Destroy(part);
            }
            attachedWormParts.Clear();

            foreach (GameObject part in wormPartsInInventory)
            {
                Destroy(part);
            }
            wormPartsInInventory.Clear();
        }

        public void SetColor(Material bodyMaterial, Material headMaterial, Material deadMaterial)
        {
            wormHead.GetComponent<WormHead>().SetMaterial(headMaterial);

            foreach (GameObject wormSegment in wormPartsInInventory)
            {
                wormSegment.GetComponent<CreatureBodySegment>().SetMaterial(bodyMaterial);
            }
            
            GetComponent<WormRenderer>().SetMaterial(bodyMaterial);
        }
        
        public void SetWormGrounding(float delta)
        {
            foreach (var segment in SegmentParts)
                segment.RefreshGrounding(delta);

            foreach (var part in attachedWormParts)
                part.GetComponent<CreaturePart>().RefreshGrounding(delta);

            IsWormGrounded = false;

            foreach (var segment in SegmentParts)
            {
                if (segment.IsGrounded)
                {
                    IsWormGrounded = true;
                    IsWormGroundedBySegments = true;
                    return;
                }
            }

            IsWormGroundedBySegments = false;

            foreach (var part in attachedWormParts)
            {
                if (part.GetComponent<CreaturePart>().IsGrounded)
                {
                    IsWormGrounded = true;
                    return;
                }
            }
        }
        
        #endregion
        
        #region Private Methods
        private void RotateVisualHead()
        {
            if (thirdPersonCamera == null)
            {
                Debug.LogWarning("RotateVisualHead: thirdPersonCamera is NULL!");
                return;
            }

            Vector3 cameraForward = thirdPersonCamera.transform.forward;
            cameraForward.y += GameParameters.VisualHeadVerticalOffset;
            cameraForward.Normalize();

            if (cameraForward.sqrMagnitude < 0.01f) return;

            if (headGraphics == null)
            {
                var pt = wormHead.GetComponent<PredictedTransform>();
                headGraphics = (pt != null && pt.graphics != null) ? pt.graphics : wormHead;
            }

            float signedAngle = Vector3.SignedAngle(headGraphics.forward, cameraForward, Vector3.up);
            float clampedAngle = Mathf.Clamp(signedAngle, -90f, 90f);
            wormVisualHead.rotation = Quaternion.AngleAxis(clampedAngle, Vector3.up) * headGraphics.rotation;
        }

        #endregion
    }
}