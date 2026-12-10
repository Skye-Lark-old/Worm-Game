using System.Collections.Generic;
using CreatureBuilder;
using CreatureParts;
using PurrNet;
using PurrNet.Prediction;
using UnityEngine;

namespace Player
{
    public class PlayerPartAttachment : NetworkBehaviour
    {
        private struct PendingPart
        {
            public PredictedObjectID ID;
            public int PartId;
            public int SegmentIndex;      // -1 = head
            public Vector3 LocalPos;
            public Quaternion LocalRot;
            public float EnqueuedAt;
            public Vector3 AttachPos;
            public Quaternion AttachRot;
        }
        private readonly Queue<PendingPart> pending = new Queue<PendingPart>();
        
        #region Built In Methods
        
        private void Update()
        {
            if (pending.Count == 0) return;

            PendingPart d = pending.Peek();
            if (Time.unscaledTime - d.EnqueuedAt > 10f)
            {
                Debug.LogWarning($"[Attach] gave up waiting for part {d.ID} to appear on this peer");
                pending.Dequeue();
                return;
            }

            if (TryAttachDuplicatedPart(d)) pending.Dequeue();
        }
        
        #endregion

        #region Attaching

        public void AttachCreatureParts(List<GameObject> parts, List<PartPair> partPairs)
        {
            foreach (GameObject part in parts)
            {
                PartDragging partDragging = part.GetComponent<PartDragging>();

                if (partDragging != null && partDragging.isClamped)
                {
                    AddPartToWorm(part);
                    Destroy(part);
                }
                else
                {
                    ReturnPartToPlayerInventory(part, partPairs);
                }
            }

            parts.Clear();
        }

        private void AddPartToWorm(GameObject creaturePart)
        {
            AttachablePart attachablePart = creaturePart.GetComponent<AttachablePart>();
            PartDragging dragging = creaturePart.GetComponent<PartDragging>();
            Rigidbody attachedSegment = attachablePart.attachedSegmentRigidbody;
            if (attachedSegment == null)
            {
                Debug.LogError($"[Attach] {creaturePart.name} has no attachedSegmentRigidbody");
                return;
            }

            var p = GetComponent<Player>();

            int segmentIndex;
            if (attachedSegment.transform == p.wormHead) segmentIndex = -1;
            else
            {
                segmentIndex = p.wormBodySegments.IndexOf(attachedSegment.transform);
                if (segmentIndex < 0)
                {
                    Debug.LogError("[Attach] part is attached to something that isn't a worm segment");
                    return;
                }
            }

            int partId = PartRegistry.IdOf(dragging.partData);
            Vector3 localPos = attachedSegment.transform.InverseTransformPoint(attachablePart.attachmentPosition);
            Quaternion localRot = Quaternion.Inverse(attachedSegment.transform.rotation) * attachablePart.attachmentRotation;

            AddAttachedPartServerSide(partId, segmentIndex, localPos, localRot,
                attachablePart.attachmentPosition, attachablePart.attachmentRotation);
        }

        [ServerRpc]
        public void AddAttachedPartServerSide(int partId, int segmentIndex, Vector3 localPos, Quaternion localRot, Vector3 attachPos, Quaternion attachRot)
        {
            var p = GetComponent<Player>();
            if (!PartRegistry.TryGet(partId, out CreaturePartData data))
            {
                Debug.LogError($"[Attach] unknown part id {partId}");
                return;
            }

            Transform seg = segmentIndex < 0 ? p.wormHead
                          : segmentIndex < p.wormBodySegments.Count ? p.wormBodySegments[segmentIndex] : null;
            if (seg == null) { Debug.LogError("[Attach] bad segment index on server"); return; }

            Vector3 worldPos = seg.TransformPoint(localPos);
            Quaternion worldRot = seg.rotation * localRot;
            
            PredictedObjectID? id = p.predictionManager.hierarchy.Create(
                data.prefab,
                p.transform.InverseTransformPoint(worldPos),
                Quaternion.Inverse(p.transform.rotation) * worldRot,
                p,
                p.owner);

            if (id == null)
            {
                Debug.LogError("[Attach] part create failed (is the prefab in PredictedPrefabs?)");
                return;
            }

            AddAttachedPartForClients(id.Value, partId, segmentIndex, localPos, localRot, attachPos, attachRot);
        }

        [ObserversRpc(runLocally: true)]
        public void AddAttachedPartForClients(PredictedObjectID partObjectId, int partId, int segmentIndex, Vector3 localPos, Quaternion localRot, Vector3 attachPos, Quaternion attachRot)
        {
            pending.Enqueue(new PendingPart
            {
                ID = partObjectId, PartId = partId, SegmentIndex = segmentIndex,
                LocalPos = localPos, LocalRot = localRot, 
                AttachPos = attachPos, AttachRot = attachRot,
                EnqueuedAt = Time.unscaledTime
            });
        }

        private bool TryAttachDuplicatedPart(PendingPart d)
        {
            var p = GetComponent<Player>();
            if (p.wormBodySegments.Count < p.WormSegmentCount) return false;                        
            if (!p.predictionManager.hierarchy.TryGetGameObject(d.ID, out GameObject part)) return false;   
            if (!PartRegistry.TryGet(d.PartId, out CreaturePartData data)) return true;                     

            Transform segment = d.SegmentIndex < 0 ? p.wormHead : p.wormBodySegments[d.SegmentIndex];
            Rigidbody segmentRigidbody = segment.GetComponent<Rigidbody>();
            var attachablePart = part.GetComponent<AttachablePart>();
            var partDragging = part.GetComponent<PartDragging>();
            var partRigidbody = part.GetComponent<Rigidbody>();
            if (attachablePart == null || partRigidbody == null)
            {
                Debug.LogError($"[Attach] {part.name} needs AttachablePart and a Rigidbody");
                return true;
            }
            
            part.transform.position = segment.TransformPoint(d.LocalPos);
            part.transform.rotation = segment.rotation * d.LocalRot;
            Physics.SyncTransforms();

            attachablePart.attachedSegmentRigidbody = segmentRigidbody;
            attachablePart.attachmentPosition = d.AttachPos;
            attachablePart.attachmentRotation = d.AttachRot;
            attachablePart.SetLocalOffsets(d.LocalPos, d.LocalRot);

            p.attachedWormParts.Add(part);

            if (partDragging != null) { partDragging.DeselectPart(); partDragging.enabled = false; }

            partRigidbody.isKinematic = false;
            partRigidbody.useGravity = true;
            attachablePart.ConfigureRigidBody(partRigidbody, data.mass);

            LegPart leg = part.GetComponent<LegPart>();
            if (leg != null)
            {
                p.MaxVelocity += GameParameters.LegMaxVelocityIncrease;
                leg.enabled = true;
            }

            RefreshLegOrder(p);

            Transform endPoint = partDragging != null ? partDragging.endPoint : null;
            if (endPoint == null) return true;

            attachablePart.ConfigureHingeJoint(endPoint);                      
            p.GetComponent<WormPhysics>().IgnorePartCollisionWithWorm(part, segmentRigidbody.transform);
            return true;
        }

        private void RefreshLegOrder(Player p)
        {
            var legParts = new List<LegPart>();
            foreach (GameObject part in p.attachedWormParts)
            {
                if (part == null) continue;
                LegPart leg = part.GetComponent<LegPart>();
                if (leg != null) legParts.Add(leg);
            }

            float totalTime = GameParameters.LegMoveTime;
            for (int i = 0; i < legParts.Count; i++)
                legParts[i].timeOffset = i * (totalTime / legParts.Count);
        }

        #endregion

        #region Removing / clearing

        private void DestroyPart(GameObject part)
        {
            if (part == null) return;

            var p = GetComponent<Player>();
            p.attachedWormParts.Remove(part);
            if (p.predictionManager.hierarchy.TryGetId(part, out PredictedObjectID id))
                DeletePartServerSide(id);        
            else
                Destroy(part);                  
        }

        [ServerRpc]
        private void DeletePartServerSide(PredictedObjectID id)
        {
            GetComponent<Player>().predictionManager.hierarchy.Delete(id);
        }

        [ServerRpc]
        public void ClearAttachedParts()
        {
            ClearAttachedPartsObserverSide();
        }

        [ObserversRpc]
        private void ClearAttachedPartsObserverSide()
        {
            GetComponent<Player>().attachedWormParts.Clear();
        }

        #endregion

        public void AddAlreadyAttachedParts()
        {
            if (!isOwner) return;
            foreach (GameObject part in new List<GameObject>(LocalPlayer.Instance.attachedWormParts))
            {
                if (part == null) continue;
                AddAlreadyAttachedPart(part);
            }

            ClearAttachedParts();
        }

        #region Private Methods

        private void ReturnPartToPlayerInventory(GameObject part, List<PartPair> partPairs)
        {
            string partName = part.name.Replace("(Clone)", "").Trim();

            foreach (var pair in partPairs)
            {
                if (pair.part3DPrefab != null && pair.part3DPrefab.name == partName)
                {
                    GetComponent<Player>().wormPartsInInventory.Add(pair.cardPrefab);
                    Destroy(part);
                    return;
                }
            }

            Destroy(part);
        }

        private void AddAlreadyAttachedPart(GameObject part)
        {
            var netRb = part.GetComponent<PredictedRigidbody>();
            if (netRb != null) netRb.enabled = false;

            PartDragging partDraggingComponent = part.GetComponent<PartDragging>();
            GameObject prefab = partDraggingComponent.Prefab;

            if (prefab == null)
            {
                Debug.LogWarning($"Prefab reference is null for {part.name}");
                return;
            }
            
            LegPart legPart = part.GetComponent<LegPart>();
            if (legPart != null)
            {
                GetComponent<Player>().MaxVelocity -= GameParameters.LegMaxVelocityIncrease;
                legPart.enabled = false;
            }

            CreateDuplicatePart(part, prefab);
        }

        private void CreateDuplicatePart(GameObject part, GameObject prefab)
        {
            Vector3 position = part.GetComponent<AttachablePart>().attachmentPosition;
            Quaternion rotation = part.GetComponent<AttachablePart>().attachmentRotation;

            GameObject newPart = UnityProxy.InstantiateDirectly(prefab, position, rotation);
            newPart.GetComponent<PredictedRigidbody>().enabled = false;
            newPart.GetComponent<Rigidbody>().isKinematic = true;
            newPart.GetComponent<Rigidbody>().useGravity = false;

            AttachablePart newAttachablePart = newPart.GetComponent<AttachablePart>();
            AttachablePart oldAttachablePart = part.GetComponent<AttachablePart>();
            newAttachablePart.attachedSegmentRigidbody = oldAttachablePart.attachedSegmentRigidbody;
            newAttachablePart.attachmentPosition = oldAttachablePart.attachmentPosition;
            newAttachablePart.attachmentRotation = oldAttachablePart.attachmentRotation;

            DontDestroyOnLoad(newPart);
            newPart.name = prefab.name;
            newPart.transform.localScale = part.transform.localScale;

            PartDragging partDragging = newPart.GetComponent<PartDragging>();

            CreatureBuilder.CreatureBuilder creatureBuilder = FindFirstObjectByType<CreatureBuilder.CreatureBuilder>();

            if (partDragging != null)
            {
                partDragging.enabled = true;
                creatureBuilder.ResetPartDragging(partDragging);
                partDragging.Clamp();
            }

            LegPart legPart = newPart.GetComponent<LegPart>();
            if (legPart != null)
            {
                legPart.enabled = false;
            }

            creatureBuilder.parts.Add(newPart);
            DestroyPart(part);
        }

        #endregion
    }
}