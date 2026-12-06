using CreatureBuilder;
using CreatureParts;
using PurrNet.Pooling;
using PurrNet.Prediction;
using PurrNet.Prediction.StateMachine;
using UnityEngine;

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
            
            player.wormHeadCopy = DuplicatePartForDeath(player.wormHead.gameObject, player.headPrefab, currentState.deadPartIds);
            foreach (Transform bodySegment in player.wormBodySegments)
                DuplicatePartForDeath(bodySegment.gameObject, player.wormSegmentPrefab, currentState.deadPartIds);
            foreach (GameObject attachedPart in player.attachedWormParts)
                DuplicatePartForDeath(attachedPart, attachedPart.GetComponent<PartDragging>().partData.prefab, currentState.deadPartIds);
                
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
