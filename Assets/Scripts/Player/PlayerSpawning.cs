using System;
using System.Collections;
using GameLoop;
using UnityEngine;
using UnityEngine.SceneManagement;


namespace Player
{
    public class PlayerSpawning : MonoBehaviour
    {
        public event Action OnWormRespawn;
        
        #region public variables

        public Player player;
        public DeathScreenUI deathScreenUI;
        public PlayerHelpers playerHelpers;

        #endregion
        
        #region Private variables
        
        private Vector3 spawnPoint = new Vector3(); //default
        private Quaternion spawnRotation = Quaternion.Euler(0, 90, 0); // default
        
        private readonly Vector3 creatureBuildingSpawnPoint = new Vector3(0, 2, 0f);
        private Quaternion headRotationInCreatureBuilder = Quaternion.Euler(0, 180, 0);

        #endregion

        #region Built-In Methods

        void Start()
        {
            player = GetComponent<Player>();
            playerHelpers = GetComponent<PlayerHelpers>();

            if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                deathScreenUI = FindFirstObjectByType<DeathScreenUI>();
            }
        }

        private void OnDestroy()
        {
            if (player != null) LocalPlayer.Unregister(player);
        }
        
        #endregion
        
        #region Public Methods
        
        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            spawnPoint = position;
            spawnRotation = rotation;
        }
        
        #endregion
        
        #region Player Spawning By Scene
        
        public void SpawnPlayerInLobbyScene()
        {
            GetComponent<WormPhysics>().ToggleWormKinematics(false);
        }
        
        public IEnumerator SetWormInCreatureBuilderScene()
        {
            var wormPhysics = GetComponent<WormPhysics>();
            
            wormPhysics.MakeWormKinematic();
            SetWormRotation(headRotationInCreatureBuilder);
            wormPhysics.PositionWormSegments(creatureBuildingSpawnPoint);
            
            yield return new WaitUntil(() => FindFirstObjectByType<CreatureBuilder.CreatureBuilder>() != null);

            if (player.owner == player.predictionManager.localPlayer)
            {
                GetComponent<PlayerPartAttachment>().AddAlreadyAttachedParts();
                player.wormVisualHead.rotation = headRotationInCreatureBuilder;
                playerHelpers.EnableWormVisually();
            }
            else
            {
                playerHelpers.DisableWormVisually();
            }
            yield return null;
        }
        
        public void SpawnWormInGame()
        {
            SetWormPosition(spawnPoint);
            SetWormRotation(spawnRotation);
            playerHelpers.EnableParts();
            playerHelpers.EnableWormVisually();
            
            if (player.isOwner)
            {
                player.thirdPersonCamera = Camera.main?.gameObject;
            }
            GetComponent<WormPhysics>().ToggleWormCollisions(true);
            GetComponent<WormPhysics>().ToggleWormKinematics(false);
            OnWormRespawn?.Invoke();
        }
        
        #endregion
        
        #region Private Methods
        
        private void SetWormRotation(Quaternion orientation)
        {
            player.wormHead.rotation = orientation;
            player.wormVisualHead.localRotation = Quaternion.identity;
            foreach (Transform segment in player.wormBodySegments)
            {
                segment.rotation = orientation;
            }
        }
        
        private void SetWormPosition(Vector3 spawnPosition)
        {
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
        
        #endregion
    }
}
