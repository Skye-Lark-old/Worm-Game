using CreatureBuilder;
using CreatureParts;
using GameLoop;
using PurrNet.Pooling;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace Player.PlayerStates
{
    public class PlayerDeadInGameState : PredictedStateNode<PlayerDeadInGameState.State>
    {
        [SerializeField] private Player player;
        
        public struct State : IPredictedData<State>
        {
            public DisposableList<PredictedObjectID> deadPartIds;
            public float deadPartTimer;

            public void Dispose()
            {
                deadPartIds.Dispose();
            }
        }

        public override void Enter()
        {
            currentState.deadPartIds = DisposableList<PredictedObjectID>.Create();
            OnPlayerDeath();
            HandleDeathObservers();
            
            CreateDeadParts();
                
            currentState.deadPartTimer = GameParameters.DeadPartDeleteTime;

            GetComponent<WormPhysics>().ToggleWormCollisions(false);
            GetComponent<WormPhysics>().ToggleWormKinematics(true);
        }

        protected override void StateSimulate(ref State state, float delta)
        {
            if (state.deadPartIds.Count > 0)
            {
                state.deadPartTimer -= delta;
                if (state.deadPartTimer <= 0f)
                    DeleteDeadParts(state.deadPartIds);
            }
        }
        
        public override void Exit()
        {
            DeleteDeadParts(currentState.deadPartIds);
            player.SwitchToState(player.playerAliveInGameState);
        }
        
        public void OnPlayerDeath()
        {
            if (!GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                return;
            }
            
            if (!player.canDie)
            {
                return;
            }
            player.deathRequested = true;
            
            //OnWormDeath?.Invoke();
            
            if (isOwner) player.currentPlayerHealth = 0;

            player.thirdPersonCamera.GetComponent<CinemachineBrain>().enabled = false;

            if (player.playerSpawning.deathScreenUI != null)
            {
                player.playerSpawning.deathScreenUI.EnableDeathUI();
            }
            else
            {
                player.playerSpawning.deathScreenUI = FindFirstObjectByType<DeathScreenUI>();
            }

            player.IsInvincible = true;
            
            player.wantsDie = true;
            
            player.playerSpawning.TryToRespawn();
        }
        
        public void HandleDeathObservers()
        {
            player.playerSpawning.DisableWormVisually();
            
            DisablePartForDeath(player.wormHead.gameObject);
            
            foreach (Transform bodySegment in player.wormBodySegments)
            {
                DisablePartForDeath(bodySegment.gameObject);
            }
    
            foreach (GameObject attachedPart in player.attachedWormParts)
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

        private void CreateDeadParts()
        {
            player.wormHeadCopy = DuplicatePartForDeath(player.wormHead.gameObject, player.headPrefab, currentState.deadPartIds);
            foreach (Transform bodySegment in player.wormBodySegments)
                DuplicatePartForDeath(bodySegment.gameObject, player.wormSegmentPrefab, currentState.deadPartIds);
            foreach (GameObject attachedPart in player.attachedWormParts)
                DuplicatePartForDeath(attachedPart, attachedPart.GetComponent<PartDragging>().partData.prefab, currentState.deadPartIds);
        }
        
        private GameObject DuplicatePartForDeath(GameObject original, GameObject sourcePrefab, DisposableList<PredictedObjectID> deadIds)
        { 
            PredictedObjectID? id = predictionManager.hierarchy.Create(
                sourcePrefab, original.transform.position, original.transform.rotation);
            GameObject copy = id.GetGameObject(predictionManager);
            if (copy == null)
            {
                Debug.LogWarning($"Could not create dead part from {sourcePrefab.name}, is it in the registered prefab list?");
                return null; 
            }

            deadIds.Add(id.Value);
            
            if (copy.GetComponent<DeadBodyPart>() == null)
                copy.AddComponent<DeadBodyPart>();
            
           if (copy.GetComponent<CreatureBodySegment>() != null)
           {
               copy.GetComponent<CreatureBodySegment>().visualBodySegment.GetComponent<MeshRenderer>().material =
                   original.GetComponent<CreatureBodySegment>().visualBodySegment.GetComponent<MeshRenderer>().material;
               print("copy material set to: " + copy.GetComponent<CreatureBodySegment>().visualBodySegment.GetComponent<MeshRenderer>().material);
           }
           else if (copy.GetComponent<WormHead>() != null)
           {
               copy.GetComponent<WormHead>().wormVisualHeadWithMaterial.GetComponent<MeshRenderer>().material =
                   original.GetComponent<WormHead>().wormVisualHeadWithMaterial.GetComponent<MeshRenderer>().material;
           }
           
           Rigidbody originalRb = original.GetComponent<Rigidbody>();
           Rigidbody copyRb = copy.GetComponent<Rigidbody>();
    
            if (originalRb != null && copyRb != null)
            {
                copyRb.isKinematic = false;
                copyRb.useGravity = true;
                copyRb.linearVelocity = originalRb.linearVelocity * GameParameters.DeadPartVelocityMultiplier;
                copyRb.angularVelocity = originalRb.angularVelocity * GameParameters.DeadPartVelocityMultiplier;
            }
            
            foreach (Joint joint in copy.GetComponents<Joint>())
                Destroy(joint);
            foreach (Joint joint in copy.GetComponentsInChildren<Joint>())
                Destroy(joint);

            return copy;
        }
        
        private void DeleteDeadParts(DisposableList<PredictedObjectID> ids)
        {
            for (int i = 0; i < ids.Count; i++)
                predictionManager.hierarchy.Delete(ids[i]);
            ids.Clear();
            player.wormHeadCopy = null;
        }
        
    }
}
