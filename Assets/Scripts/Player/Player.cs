using System;
using System.Collections.Generic;
using CreatureParts;
using GameLoop;
using multiplayer;
using Player.PlayerStates;
using PurrNet;
using PurrNet.Pooling;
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
        
        private int ticksThisFrame, dbgFrames;
        private float statMaxLag;
        private PredictedTransform headPT;
        private CreaturePart headPart;
        private bool loggedFirstTick;
        
        public struct State : IPredictedData<State>
        {
            public bool isDead;
            public bool wormBuilt;
            public WormState wormState;              
            public DisposableList<PredictedObjectID> segmentIds;
            public DisposableList<PredictedObjectID> deadPartIds;
            public float health;
            public void Dispose()
            {
                segmentIds.Dispose();
                deadPartIds.Dispose();
            }
        }
        
        protected override State GetInitialState() => new State
        {
            segmentIds = DisposableList<PredictedObjectID>.Create(),
            deadPartIds = DisposableList<PredictedObjectID>.Create(),
            health = GameParameters.DefaultPlayerHealth
        };

        public struct Input : IPredictedData
        { 
            public Vector3 lookForward;
            public bool die, respawn;
            public Vector3 respawnPosition;
            public Quaternion respawnRotation;
            public float health;
            public bool healthValid;
            public void Dispose() {}
        }
        
        protected override void Simulate(Input input, ref State state, float delta)
        {
            if (input.healthValid) state.health = Mathf.Clamp(input.health, 0f, maxPlayerHealth);
            
            CurrentState = state.wormState;

            SimulateInternal(input, ref state, delta);

            // save them back so a rollback restores them
            state.wormState = CurrentState;
        }

        protected void SimulateInternal(Input input, ref State state, float delta)
        {
            ticksThisFrame++;
            
            if (!loggedFirstTick) { loggedFirstTick = true;
                Debug.Log($"[Worm] first Simulate tick owner={owner} isOwner={isOwner} wormBuilt={state.wormBuilt}"); }
            
            if (!state.wormBuilt && wormConstructor.CreateWormSegments(state.segmentIds))
                state.wormBuilt = true;                          

            if (!wormWired && wormConstructor.TryWireWorm(state.segmentIds))
            {
                wormWired = true;
                wormHeadBut.CacheParts();
                playerSpawning.OnWormWired();
            }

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
            
            wormForwardMovement.lookDirection = input.lookForward;

            CurrentState = state.isDead ? WormState.Dead : WormState.Alive;
            if (state.isDead) { inSimulate = false; return; }
            
            inSimulate = false;
        }
        
        private void SwitchToState(IPredictedStateNodeBase node)
        {
            if (stateMachine.currentStateNode != node) stateMachine.SetState(node);
        }
        
        protected override void UpdateInput(ref Input input)
        {
            input.health = currentPlayerHealth;
            input.healthValid = true;
            
            if (thirdPersonCamera != null) input.lookForward = thirdPersonCamera.transform.forward;
            
            input.die |= wantsDie;  wantsDie = false;
            if (wantsRespawn)
            {
                input.respawn = true;
                input.respawnPosition = respawnPos;
                input.respawnRotation = respawnRot;
                wantsRespawn = false;
            }
        }
        
        private void LateUpdate()
        {
            if (isOwner)
            {
                statFrames++; statTicks += ticksThisFrame; statMaxTicks = Mathf.Max(statMaxTicks, ticksThisFrame);
                statTimer += Time.unscaledDeltaTime;
                
                if (isOwner && wormHead != null)
                {
                    if (headPT == null) headPT = wormHead.GetComponent<PredictedTransform>();
                    if (headPT != null && headPT.graphics != null)
                        statMaxLag = Mathf.Max(statMaxLag, Vector3.Distance(wormHead.position, headPT.graphics.position));
                }
                
                if (statTimer >= 2f)
                {
                    rollbackCount = 0;
                    
                    statTimer = 0; statFrames = 0; statTicks = 0; statMaxTicks = 0;
                    statMaxLag = 0;
                }
            }
            ticksThisFrame = 0;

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
        
        protected override void UpdateView(State viewState, State? verified)
        {
            if (!isOwner) currentPlayerHealth = viewState.health;
        
            if (viewState.isDead == viewWasDead) return;
            
            if (viewState.isDead == viewWasDead) return;
            viewWasDead = viewState.isDead;
        
            if (viewState.isDead) { OnWormDeath?.Invoke(); HandleDeathObservers(); }
            else playerSpawning.HandleRespawnVisuals();
        }
        
        private void OnRollbackFinished()
        {
            if (!wormWired) return;
            foreach (Transform s in wormBodySegments)     
                if (s == null) { wormWired = false; return; }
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
        public bool wormWired;

        public GameObject headPrefab;
        
        public bool inSimulate;
        
        private bool wantsDie, wantsRespawn, deathRequested, viewWasDead;
        private Vector3 respawnPos;
        private Quaternion respawnRot;
        
        public float attackTimer;
        
        private WormConstructor wormConstructor;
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
        [SerializeField] private PlayerInLobbyState playerInLobbyState;
        [SerializeField] private PlayerStaticState playerStaticState;
        [SerializeField] public PlayerAliveInGameState playerAliveInGameState;
        [SerializeField] private PlayerDeadInGameState playerDeadInGameState;
        [SerializeField] private EmptyState emptyState;
        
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

            predictionManager.onRollbackFinished -= OnRollbackFinished;
            predictionManager.onRollbackFinished += OnRollbackFinished;

            playerID = owner.Value;
            
            if (isServer && PlayerRegister.Players != null && !PlayerRegister.Players.ContainsKey(playerID))
                PlayerRegister.RegisterClient(playerID, true, true);

            playerSpawning.InitialSpawn();
        }
        
        protected override void Destroyed()
        {
            if (predictionManager != null) predictionManager.onRollbackFinished -= OnRollbackFinished;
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
            
            //this.GetComponent<PlayerNetwork>().RequestDeath();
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
            if (!wormWired) return false;          // not built yet; nothing to clean
            int removed = wormBodySegments.RemoveAll(s => s == null);
            if (removed > 0)
            {
                Debug.LogWarning($"[Worm] removed {removed} dead segment refs, forcing rewire");
                wormWired = false;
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