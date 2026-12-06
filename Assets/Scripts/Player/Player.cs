using System;
using System.Collections.Generic;
using CreatureParts;
using GameLoop;
using multiplayer;
using Player.PlayerStates;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Player
{
    public enum WormState
    {
        Alive,
        Dead
    }

    public struct HitInfo
    {
        public float damage;
        public Vector3 contactPoint;
        public Vector3 direction;
    }

    public class Player : PredictedIdentity<Player.Input, Player.State>
    {
        #region Purrdiction
        public struct State : IPredictedData<State>
        {
            public bool isDead;
            public WormState wormState;              
            public float health;
            public void Dispose() { }
        }
        
        protected override State GetInitialState() => new State
        {
            health = GameParameters.DefaultPlayerHealth
        };

        public struct Input : IPredictedData
        { 
            public bool die, respawn;
            public Vector3 respawnPosition;
            public Quaternion respawnRotation;
            public float health;
            public void Dispose() {}
        }
        
        protected override void Simulate(Input input, ref State state, float delta)
        {
            state.health = Mathf.Clamp(input.health, 0f, maxPlayerHealth);
            
            CurrentState = state.wormState;

            SimulateInternal(input, ref state, delta);

            // save them back so a rollback restores them
            state.wormState = CurrentState;
        }

        protected void SimulateInternal(Input input, ref State state, float delta)
        {
            if (input.die && !state.isDead)
            {
                state.isDead = true;
            }
            else if (input.respawn)
            {
                state.isDead = false;
                playerSpawning.TeleportWorm(input.respawnPosition, input.respawnRotation);
                GetComponent<WormPhysics>().ToggleWormCollisions(true);
                GetComponent<WormPhysics>().ToggleWormKinematics(false);
            }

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
                if (state.isDead)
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
            
            if (!isPlayerActive) return;
            
            inSimulate = true;

            CurrentState = state.isDead ? WormState.Dead : WormState.Alive;
            if (state.isDead) { inSimulate = false; return; }
            
            inSimulate = false;
        }
        
        public void SwitchToState(IPredictedStateNodeBase node)
        {
            var currentState = stateMachine.currentStateNode;
            if (currentState == null || currentState is PlayerNotBuiltState) return;
            if (currentState != node) stateMachine.SetState(node);
        }
        
        protected override void UpdateInput(ref Input input)
        {
            input.health = currentPlayerHealth;
            
            input.die |= wantsDie;  wantsDie = false;
            if (wantsRespawn)
            {
                input.respawn = true;
                input.respawnPosition = respawnPos;
                input.respawnRotation = respawnRot;
                wantsRespawn = false;
            }
        }
        
        protected override void UpdateView(State viewState, State? verified)
        {
            if (!isOwner) currentPlayerHealth = viewState.health;
        
            if (viewState.isDead == viewWasDead) return;
            
            if (viewState.isDead == viewWasDead) return;
            viewWasDead = viewState.isDead;
        
            if (viewState.isDead) { OnWormDeath?.Invoke(); HandleDeathObservers(); }
            else playerSpawning.HandleRespawnVisuals();
        }
        
        private void LateUpdate()
        {
            if (isPlayerActive && thirdPersonCamera != null) RotateVisualHead();
        }
        
        private void OnDrawGizmos()
        {
            if (wormHead == null) return;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(wormHead.position, 0.45f);
        }
        
        public void RequestRespawn(Vector3 position, Quaternion rotation)
        {
            wantsRespawn = true; respawnPos = position; respawnRot = rotation; deathRequested = false;
        }
        
        #endregion
        
        #region Public Properties
        [Header("Public Properties")]

        public string PlayerName = "";

        public PlayerID playerID;
        
        public WormState CurrentState { get; set; }
        
        public bool IsWormGrounded { get; set; }
        public bool IsWormGroundedBySegments { get; set; }
        public float MaxVelocity { get; set; }
        
        public readonly List<CreaturePart> segmentParts = new();
        
        public bool IsInvincible { get; set; }

        public bool canDie = false;

        public GameObject headPrefab;
        
        public bool inSimulate;
        
        private bool wantsDie, wantsRespawn, deathRequested, viewWasDead;
        private Vector3 respawnPos;
        private Quaternion respawnRot;
        
        public float attackTimer;
        
        public WormConstructor wormConstructor;
        private bool wormSetupDone; 
        private Transform headGraphics;
        private int rollbackCount;
        
        #endregion
        
        #region public variables
        public PlayerRegister.PlayerData RegisterData => PlayerRegister.Players[playerID];
        
        public int playerScore = 1;
        public float maxPlayerHealth = GameParameters.DefaultPlayerHealth;
        public float currentPlayerHealth = GameParameters.DefaultPlayerHealth;

        public GameObject thirdPersonCamera;
        public CinemachineImpulseSource screenShakeImpulseSource;
        public GameObject wormSegmentPrefab;
        public Transform wormHead;
        public Transform wormVisualHead;
        [System.NonSerialized] public List<Transform> wormBodySegments = new();
        public List<GameObject> attachedWormParts;
        public List<GameObject> wormPartsInInventory;

        public PlayerSpawning playerSpawning;
        public WormForwardMovement wormForwardMovement;
        
        public GameObject wormHeadCopy;
        
        public WormJump wormJump;
        public WormHeadBut wormHeadBut;
    
        public readonly int WormSegmentCount = GameParameters.WormSegmentCount;
        public readonly float MaxPartDistance = GameParameters.SegmentMaxPartDistance;

        public string playerTeam;
        
        public Material DeadBodyPartMaterial;
        private float statTimer; private int statFrames, statTicks, statMaxTicks;
        public bool isPlayerActive = false;
        
        public PredictedStateMachine stateMachine;
        [SerializeField] public PlayerNotBuiltState playerNotBuiltState;
        [SerializeField] public PlayerInLobbyState playerInLobbyState;
        [SerializeField] public PlayerStaticState playerStaticState;
        [SerializeField] public PlayerAliveInGameState playerAliveInGameState;
        [SerializeField] public PlayerDeadInGameState playerDeadInGameState;
        [SerializeField] public EmptyState emptyState;
        
        #endregion
        
        #region Events
        
        public event Action<HitInfo> OnTakeDamage;
        public event Action<string> OnPlayerTeamChanged;
        public event Action OnWormMoveForwardStart;
        public event Action OnWormMoveForwardEnd;
        public event Action OnWormJump;
        
        public event Action OnWormHeadbutCharge;
        
        public event Action OnWormHeadbutLaunch;
        
        public event Action<Vector3> OnWormHeadbutHitBall;
        
        public event Action OnWormHeadbutHitPlayer;
        
        public event Action OnWormHeadbutHitShell;
        public event Action OnWormHeadbutHitOther;
        
        public event Action OnWormDeath;
        
        #endregion
        
        #region private variables
        
        #endregion
    
        #region Built-In Methods
        
        private void FixedUpdate()
        {
            if (!isPlayerActive) return;
            
            if (isOwner)
            {
                if (currentPlayerHealth < maxPlayerHealth && CurrentState != WormState.Dead)
                {
                    currentPlayerHealth += GameParameters.PlayerHealthRegen;
                }
            }
        }

        protected override void LateAwake()
        {
            wormConstructor = GetComponent<WormConstructor>();
            playerSpawning = GetComponent<PlayerSpawning>();
            SwitchToState(playerNotBuiltState);

            playerID = owner.Value;
            
            if (isServer && PlayerRegister.Players != null && !PlayerRegister.Players.ContainsKey(playerID))
                PlayerRegister.RegisterClient(playerID, true, true);

            playerSpawning.InitialSpawn();
        }
        
        #endregion

        #region Public Methods
        
        public void ActivatePlayer() => isPlayerActive = true;
        public void DeactivatePlayer() => isPlayerActive = false;
        
        public void SetPlayerNameFromLobby(string username, PlayerID playerID)
        {
            if (playerID == owner)
            {
                PlayerName = username;
            }
        }

        public void ApplyHeadbuttScreenShake(Vector3 velocity)
        {
            velocity *= GameParameters.HeadButtScreenShakeMultiplier;
            velocity = velocity.normalized * Mathf.Min(velocity.magnitude, GameParameters.MaxHeadbuttScreenShake);
            screenShakeImpulseSource.GenerateImpulseWithVelocity(velocity);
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
            
            DeactivatePlayer();
        }
        
        public void OnPlayerDeath()
        {
            Debug.Log("Player died");
            if (!GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                return;
            }
            
            if (CurrentState == WormState.Dead || deathRequested) return;
            
            if (CurrentState == WormState.Dead) return;
            if (!canDie)
            {
                return;
            }
            deathRequested = true;
            
            //OnWormDeath?.Invoke();
            
            CurrentState = WormState.Dead;
            if (isOwner) currentPlayerHealth = 0;

            thirdPersonCamera.GetComponent<CinemachineBrain>().enabled = false;

            if (playerSpawning.deathScreenUI != null)
            {
                playerSpawning.deathScreenUI.EnableDeathUI();
            }
            else
            {
                playerSpawning.deathScreenUI = FindFirstObjectByType<DeathScreenUI>();
            }

            IsInvincible = true;
            
            wantsDie = true;
            
            playerSpawning.TryToRespawn();
        }

        public void SetColor(Material bodyMaterial, Material headMaterial, Material deadMaterial)
        {
            wormHead.GetComponent<WormHead>().SetMaterial(headMaterial);
            DeadBodyPartMaterial = deadMaterial;

            foreach (GameObject wormSegment in wormPartsInInventory)
            {
                wormSegment.GetComponent<CreatureBodySegment>().SetMaterial(bodyMaterial);
            }
            
            GetComponent<WormRenderer>().SetMaterial(bodyMaterial);
        }
        
        public void RaiseTakeDamage(HitInfo hitInfo)
        {
            OnTakeDamage?.Invoke(hitInfo);
        }

        public void SetPlayerTeam(string team)
        {
            Debug.Log("setPlayerTeamCalled with team " + team);
            playerTeam = team;
            OnPlayerTeamChanged?.Invoke(team);
        }
        
        #endregion
        
        #region Private Methods

        public void TakeDamage(HitInfo hitInfo)
        {
            currentPlayerHealth -= hitInfo.damage;
            
            // Only invoke damage screenShake locally
            screenShakeImpulseSource.GenerateImpulseWithVelocity(Vector3.down * GameParameters.TakeDamageScreenShakeIntensity);
            RaiseTakeDamage(hitInfo);
        }
        
        public void HandleDeathObservers()
        {
            playerSpawning.DisableWormVisually();
            
            DisablePartForDeath(wormHead.gameObject);
            
            foreach (Transform bodySegment in wormBodySegments)
            {
                DisablePartForDeath(bodySegment.gameObject);
            }
    
            foreach (GameObject attachedPart in attachedWormParts)
            {
                attachedPart.SetActive(false);
            }
        }

        public void DisablePartForDeath(GameObject part)
        {
            MeshRenderer meshrenderer = part.GetComponent<MeshRenderer>();
            Rigidbody rigidbody = part.GetComponent<Rigidbody>();
            Collider collider = part.GetComponent<Collider>();
            CreaturePart creaturePart = part.GetComponent<CreaturePart>();
            CreatureBodySegment creatureBodySegment = part.GetComponent<CreatureBodySegment>();
            AttachablePart attachablePart = part.GetComponent<AttachablePart>();

            if (meshrenderer != null)
            {
                meshrenderer.enabled = false;
            }

            if (collider != null)
            {
                collider.enabled = false;
            }

            if (creaturePart != null)
            {
                creaturePart.enabled = false;
            }

            if (creatureBodySegment != null)
            {
                creatureBodySegment.visualBodySegment.SetActive(false);
            }

            if (attachablePart != null)
            {
                for (int i = 0; i < part.transform.childCount; i++)
                {
                    GameObject childGameobject = part.transform.GetChild(i).gameObject;
                    if (childGameobject.GetComponent<MeshRenderer>() != null)
                    {
                        childGameobject.GetComponent<MeshRenderer>().enabled = false;
                    }
                    if (childGameobject.GetComponent<Collider>() != null)
                    {
                        childGameobject.GetComponent<Collider>().enabled = false;
                    }
                }
            }
        }
        
        public void EnablePartForRespawn(GameObject part)
        {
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
        
        public bool SanitizeWorm()
        {
            int removed = wormBodySegments.RemoveAll(s => s == null);
            if (removed > 0)
            {
                Debug.LogWarning($"[Worm] removed {removed} dead segment refs, forcing rewire");
                return false;
            }
            return wormBodySegments.Count == WormSegmentCount;
        }
        
        public void SetWormGrounding()
        {
            IsWormGrounded = false;
            
            foreach (var segment in segmentParts)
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