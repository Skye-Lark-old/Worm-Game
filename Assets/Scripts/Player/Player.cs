using System;
using System.Collections.Generic;
using CreatureParts;
using GameLoop;
using multiplayer;
using Player.PlayerStates;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using WormLeague;

namespace Player
{
    public class Player : PredictedIdentity<Player.State>
    {
        #region Events
        
        public event Action<Vector3> OnTakeDamage;
        public event Action<Vector3> OnWormHeadbutHitBall;
        
        public event Action<string> OnPlayerTeamChanged;
        public event Action OnWormMoveForwardStart;
        public event Action OnWormMoveForwardEnd;
        public event Action OnWormJump;
        
        public event Action OnWormHeadbutCharge;
        
        public event Action OnWormHeadbutLaunch;
        
        public event Action OnWormHeadbutHitPlayer;
        
        public event Action OnWormHeadbutHitShell;
        public event Action OnWormHeadbutHitOther;
        
        public event Action OnWormDeath;
        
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
        
        public Vector3 spawnPosition;
        public Quaternion spawnRotation;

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
        
        public Material deadBodyPartMaterial;
        
        public PredictedStateMachine stateMachine;
        [SerializeField] public PlayerNotBuiltState playerNotBuiltState;
        [SerializeField] public PlayerInLobbyState playerInLobbyState;
        [SerializeField] public PlayerStaticState playerStaticState;
        [SerializeField] public PlayerAliveInGameState playerAliveInGameState;
        [SerializeField] public PlayerDeadInGameState playerDeadInGameState;
        [SerializeField] public EmptyState emptyState;
        
        #endregion
        
        #region private variables
        
        private Transform headGraphics;
        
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
        
        protected override State GetInitialState() => new State
        {
            Health = GameParameters.DefaultPlayerHealth
        };
        
        protected override void Simulate(ref State state, float delta)
        {
            if (SceneManager.GetActiveScene().name == "GameLobbyScene")
            {
                SwitchToState(playerInLobbyState);
            }
            else if ((SceneManager.GetActiveScene().name == "PartSelectionScene") || (SceneManager.GetActiveScene().name == "CreatureBuildingScene" || (SceneManager.GetActiveScene().name == "GameEndScene")))
            {
                SwitchToState(playerStaticState);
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
                if ((playerAliveInGameState.wormMovementState == PlayerAliveInGameState.WormMovementState.Attacking || playerAliveInGameState.wormMovementState == PlayerAliveInGameState.WormMovementState.InAttackCooldown))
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
                currentState.Health -= damage;
                OnTakeDamage?.Invoke(other.GetContact(0).point);
            }
        }
        
        public void SwitchToState(IPredictedStateNodeBase node)
        {
            var currentStateNode = stateMachine.currentStateNode;
            if (currentStateNode == null || currentStateNode is PlayerNotBuiltState) return;
            if (currentStateNode != node) stateMachine.SetState(node);
        }
        
        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            spawnPosition = position;
            spawnRotation = rotation;
            playerSpawning.SpawnWorm(spawnPosition, spawnRotation);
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
            deadBodyPartMaterial = deadMaterial;

            foreach (GameObject wormSegment in wormPartsInInventory)
            {
                wormSegment.GetComponent<CreatureBodySegment>().SetMaterial(bodyMaterial);
            }
            
            GetComponent<WormRenderer>().SetMaterial(bodyMaterial);
        }
        
        public void SetWormGrounding()
        {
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