using System;
using System.Collections;
using CreatureParts;
using GameLoop;
using multiplayer;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;


namespace Player
{
    public class PlayerSpawning : MonoBehaviour
    {
        #region public variables

        public Player player;
        public bool canRespawn = true;
        public DeathScreenUI deathScreenUI;

        public Vector3 spawnPoint = new Vector3(); //default
        private Vector3 CreatureBuildingSpawnPoint = new Vector3(0, 2, 0f);
        private Quaternion spawnRotation = Quaternion.Euler(0, 90, 0); // default
        private Quaternion headRotationInCreatureBuilder = Quaternion.Euler(0, 180, 0);

        private Coroutine respawnCoroutine;

        private bool isRegistered = false;
        private bool hasBeenSetup = false;
        private bool spawnPointSet = false;
        private bool hasBeenVisuallyEnabledInGameScene = false;

        private float TimeToWaitForSpawnpointSet = 1f;
        
        private bool spawnSequenceStarted;
        private bool spawnSequenceDone;
        private bool lobbySetupPending;
        private bool releasePending;

        public event Action OnWormRespawn;

        #endregion

        #region Built-In Methods

        void Start()
        {
            player = GetComponent<Player>();
            player.playerSpawning = this;

            SceneManager.sceneLoaded += OnSceneLoaded;

            if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                deathScreenUI = FindFirstObjectByType<DeathScreenUI>();
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (player != null) LocalPlayer.Unregister(player);
        }
        
        private void OnEnable()
        {
            Debug.Log($"[Spawn] OnEnable owner={(player != null ? player.owner.ToString() : "?")} started={spawnSequenceStarted} done={spawnSequenceDone}", this);

            // Rollback reconciliation can deactivate this object, which silently kills its coroutines.
            if (spawnSequenceStarted && !spawnSequenceDone && player != null && player.isOwner)
            {
                StartCoroutine(SpawnAtSpawnPoint());
                StartCoroutine(AssignPlayerTeam());
            }
        }

        #endregion
        
        #region Public Methods
        
        public void SetWormInGameScene()
        {
            Debug.Log($"[Spawn] SetWormInGameScene owner={player.owner} isOwner={player.isOwner}");

            if (!hasBeenVisuallyEnabledInGameScene) DisableWormVisually();
            
            var wp = GetComponent<WormPhysics>();
            wp.ToggleWormCollisions(false);
            wp.ToggleWormKinematics(true);

            if (player.isOwner)
            {
                SetWormInGameSceneAsOwner();
            }
            else
            {
                StartCoroutine(AssignPlayerTeam());
                EnableWormVisually();
                hasBeenVisuallyEnabledInGameScene = true;
            }
            
            if (releasePending && !player.isOwner) ApplyRelease();
        }
        
        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            spawnPoint = position;
            spawnRotation = rotation;
            spawnPointSet = true;
            Debug.Log($"[Spawn set] pos={position}\n{System.Environment.StackTrace}");
        }

        public void SetSpawnPoint(GameObject inputSpawnpoint)
            => SetSpawnPoint(inputSpawnpoint.transform.position, inputSpawnpoint.transform.rotation);

        private void SetWormInGameSceneAsOwner()
        {
            Debug.Log($"Setting worm {player.playerName} in game scene as owner");
            spawnSequenceDone = false;
            spawnSequenceStarted = true;
            StartCoroutine(SpawnAtSpawnPoint());
            StartCoroutine(AssignPlayerTeam());
        }

        public IEnumerator AssignPlayerTeam()
        {
            Debug.Log($"AssignPlayerTeam | Players null: {PlayerRegister.Players == null} | playerID: {player.playerID} | owner: {player.owner}");
            yield return new WaitUntil(() =>
                PlayerRegister.Players != null &&
                PlayerRegister.Players.ContainsKey(player.playerID) &&
                player.RegisterData.team.ToString() != "None" &&
                player.RegisterData.team.ToString() != "");
            
            string team = player.RegisterData.team.ToString();
        }
        
        public IEnumerator SetWormInCreatureBuilderScene()
        {
            var wormPhysics = GetComponent<WormPhysics>();
            
            wormPhysics.MakeWormKinematic();
            SetWormSpawnRotation(headRotationInCreatureBuilder);
            wormPhysics.PositionWormSegments(CreatureBuildingSpawnPoint);

            if (player.owner == player.predictionManager.localPlayer)
            {
                GetComponent<PlayerPartAttachment>().AddAlreadyAttachedParts();
                player.wormVisualHead.rotation = headRotationInCreatureBuilder;
            }
            else
            {
                DisableWormVisually();
            }
            yield return null;
        }
        
        public void DisableWormVisually()
        {
            GetComponent<WormRenderer>().DisableRendering();
            player.wormHead.GetComponent<WormHead>().wormVisualHeadWithMaterial.GetComponent<MeshRenderer>().enabled = false;
            
            if (transform.Find("WormMesh") != null) GetComponent<WormRenderer>().DestroyMesh();
            if (player.wormVisualHead.GetComponent<MeshRenderer>() != null) player.wormVisualHead.GetComponent<MeshRenderer>().enabled = false;
            
            GameObject visualHeadWithMaterial = player.wormHead.GetComponent<WormHead>().wormVisualHeadWithMaterial;
            visualHeadWithMaterial.GetComponent<MeshRenderer>().enabled = false;
            foreach (MeshRenderer mr in visualHeadWithMaterial.GetComponentsInChildren<MeshRenderer>())
            {
                mr.enabled = false;
            }
            Debug.Log($"[Visuals] DISABLE owner={player.owner} isOwner={player.isOwner}\n{System.Environment.StackTrace}", this);
        }

        public void EnableWormVisually()
        {
            if (player.wormVisualHead.GetComponent<MeshRenderer>() != null)
                player.wormVisualHead.GetComponent<MeshRenderer>().enabled = true;
            GameObject visualHeadWithMaterial = player.wormHead.GetComponent<WormHead>().wormVisualHeadWithMaterial;
            visualHeadWithMaterial.GetComponent<MeshRenderer>().enabled = true;
            
            GetComponent<WormRenderer>().enabled = true;
            GetComponent<WormRenderer>().Restart();
            GetComponent<WormRenderer>().EnableRendering();
            
            foreach (MeshRenderer mr in visualHeadWithMaterial.GetComponentsInChildren<MeshRenderer>())
                mr.enabled = true;
            
            foreach (MeshRenderer mr in visualHeadWithMaterial.GetComponentsInChildren<MeshRenderer>())
            {
                mr.enabled = true;
            }

            foreach (GameObject attachedPart in player.attachedWormParts)
            {
                //FIND all renderers that are children of the attached part, as long as the object itself is enabled
            }
            
        }
        
        #endregion
        
        #region Private Methods
        
        private void SetWormSpawnRotation(Quaternion orientation)
        {
            player.wormHead.rotation = orientation;
            player.wormVisualHead.localRotation = Quaternion.identity;
            foreach (Transform segment in player.wormBodySegments)
            {
                segment.rotation = orientation;
            }
        }
        
        private void SetWormSpawnPosition(Vector3 spawnPosition)
        {
            Debug.Log("spawning with position: " + spawnPosition);
            if (player.wormHead == null) return;

            player.wormHead.position = spawnPosition;
            Rigidbody headRb = player.wormHead.GetComponent<Rigidbody>();
            if (headRb != null)
            {
                headRb.position = spawnPosition;
            }

            Vector3 currentPos = player.wormHead.position;
            Vector3 backDir = -player.wormHead.forward;

            for (int i = 0; i < player.wormBodySegments.Count; i++)
            {
                currentPos += backDir * GameParameters.SegmentMaxPartDistance;
                Transform segment = player.wormBodySegments[i];
                segment.position = currentPos;
                segment.rotation = player.wormHead.rotation;

                Rigidbody rb = segment.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = currentPos;
                    rb.rotation = player.wormHead.rotation;
                }
            }
        }
        
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "CreatureBuilderScene")
            {
                StartCoroutine(SetWormInCreatureBuilderScene());
            }
            else if (GameSceneList.IsSceneAGameScene(scene.name))
            {
                
                SetWormInGameScene();
            }
            else if (scene.name == "GameLobbyScene")
            {
                SpawnPlayerInLobbyScene();
            }
            else
            {
                hasBeenVisuallyEnabledInGameScene = false;
                GetComponent<WormPhysics>().ToggleWormCollisions(false);
            }
        }
        
        #endregion
        
        #region Initial Spawning
        public void SpawnPlayerInLobbyScene()
        {
            if (player == null) player = GetComponent<Player>();
            
            lobbySetupPending = false;
            
            if (player.isOwner)
            {
                Debug.Log($"spawning player in lobby: {player.owner}");
                hasBeenVisuallyEnabledInGameScene = false;

                GetComponent<WormPhysics>().ToggleWormKinematics(false);   // was true: the owner simulates now
            }
            
            else //hard coded as all players are non kinematic in lobby
            {
                GetComponent<WormPhysics>().ToggleWormKinematics(false);
            }
            
        }
        
        #endregion
        
        #region Respawning
        
        public void TryToRespawn()
        {
            if (canRespawn)
            {
                respawnCoroutine = StartCoroutine(RespawnTimer());
            }
        }
        
        public IEnumerator RespawnTimer()
        {
            if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                float timeLeft = GameParameters.PlayerRespawnTimeInSeconds;
    
                while (timeLeft > 0)
                {
                    deathScreenUI.respawnText.text = "Respawning in " + Mathf.Ceil(timeLeft);
                    yield return new WaitForSeconds(1f);
                    timeLeft -= 1f;
                }
    
                deathScreenUI.respawnText.text = "Respawning...";
                
                StartCoroutine(RespawnPlayer());
            }
        }

        private IEnumerator RespawnPlayer()
        {
            if (player == LocalPlayer.Instance)
            {
                yield return StartCoroutine(RespawnPlayerAsOwner());
            }
        }
        
        private IEnumerator RespawnPlayerAsOwner()
        {
            Debug.Log("Respawning player as Owner" + player.playerName);
            player.currentState.Health = GameParameters.DefaultPlayerHealth;
            
            if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                player.thirdPersonCamera.GetComponent<CinemachineBrain>().enabled = true;
                deathScreenUI.DisableDeathUI();
                StartCoroutine(AssignPlayerTeam());
            }
            
            player.currentState.Health = player.maxPlayerHealth;
            player.SetSpawnPoint(spawnPoint, spawnRotation);
            yield return null;
        }
        
        private IEnumerator SpawnAtSpawnPoint()
        {
            Debug.Log("[Spawn] coroutine START");

            float elapsed = 0f;
            while (!spawnPointSet && elapsed < TimeToWaitForSpawnpointSet)
            {
                yield return new WaitForSeconds(0.1f);
                elapsed += 0.1f;
            }

            if (!spawnPointSet)
            {
                Debug.LogWarning("SpawnAtSpawnPoint timed out waiting for spawn point to be set.");
            }
            
            yield return null;

            Debug.Log($"[Spawn] wait done, spawnPointSet={spawnPointSet}, Camera.main exists={Camera.main != null}");
            deathScreenUI = FindFirstObjectByType<DeathScreenUI>();
            player.thirdPersonCamera = Camera.main?.gameObject;
            player.currentState.Health = player.maxPlayerHealth;
            
            GetComponent<WormPhysics>().ToggleWormKinematics(true);
            yield return new WaitUntil(() => player.wormBodySegments.Count == player.WormSegmentCount);
            player.GetComponent<WormConstructor>().ConstructWorm();
            //GetComponent<WormPhysics>().AddCollidersToSegments();

            yield return new WaitForFixedUpdate();
            Debug.Log("[Spawn] after fixed update");

            player.SetSpawnPoint(spawnPoint, spawnRotation);
            
            // let the tick apply it before releasing the worm
            float t = 0f;
            while (Vector3.Distance(player.wormHead.position, spawnPoint) > 0.5f && t < 1f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            
            EnableWormLocal();
            
            GetComponent<WormPhysics>().ToggleWormKinematics(false);
            spawnSequenceDone = true;
            spawnPointSet = false;
        }

        private void ApplyRelease()
        {
            releasePending = false;
            hasBeenVisuallyEnabledInGameScene = true;
            var wp = GetComponent<WormPhysics>();
            wp.ToggleWormCollisions(true);
            wp.ToggleWormKinematics(false);
            EnableWormVisually();
        }
        
        private void EnableWormLocal()
        {
            Debug.Log("[Spawn] EnableWormLocal");
            hasBeenVisuallyEnabledInGameScene = true;
            EnableWormVisually();
            GetComponent<WormPhysics>().ToggleWormCollisions(true);
        }
        
        public void TeleportWorm(Vector3 position, Quaternion rotation)
        {
            SetWormSpawnRotation(rotation);
            SetWormSpawnPosition(position);
        }
        #endregion
    }
}
