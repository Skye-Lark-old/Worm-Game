using System;
using CreatureParts;
using UnityEngine;

namespace Player
{
    public class PlayerHelpers : MonoBehaviour
    {
        public Player player;

        private void Start()
        {
            player = GetComponent<Player>();
        }
        
        public void EnableParts()
        {
            EnableWormVisually();
            EnablePartForRespawn(player.wormHead.gameObject);
            
            foreach (Transform bodySegment in player.wormBodySegments)
                EnablePartForRespawn(bodySegment.gameObject);
            
            foreach (GameObject attachedPart in player.attachedWormParts)
                EnablePartForRespawn(attachedPart.gameObject);
        }
        
        public void DisablePlayerForDeath()
        {
            DisableWormVisually();
            
            DisablePartForDeath(player.wormHead.gameObject);
            
            foreach (Transform bodySegment in player.wormBodySegments)
            {
                DisablePartForDeath(bodySegment.gameObject);
            }
    
            foreach (GameObject attachedPart in player.attachedWormParts)
            {
                DisablePartForDeath(attachedPart);
            }
        }

        public void DisableWormVisually()
        {
            GetComponent<WormRenderer>().DisableRendering();
            player.wormHead.GetComponent<WormHead>().wormVisualHeadWithMaterial.GetComponent<MeshRenderer>().enabled =
                false;

            if (transform.Find("WormMesh") != null) GetComponent<WormRenderer>().DestroyMesh();
            if (player.wormVisualHead.GetComponent<MeshRenderer>() != null)
                player.wormVisualHead.GetComponent<MeshRenderer>().enabled = false;

            GameObject visualHeadWithMaterial = player.wormHead.GetComponent<WormHead>().wormVisualHeadWithMaterial;
            visualHeadWithMaterial.GetComponent<MeshRenderer>().enabled = false;
            foreach (MeshRenderer mr in visualHeadWithMaterial.GetComponentsInChildren<MeshRenderer>())
            {
                mr.enabled = false;
            }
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

        private void EnablePartForRespawn(GameObject part)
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

        public void DisablePartForDeath(GameObject part)
        {
            MeshRenderer meshRenderer = part.GetComponent<MeshRenderer>();
            Collider partCollider = part.GetComponent<Collider>();
            CreaturePart creaturePart = part.GetComponent<CreaturePart>();
            CreatureBodySegment creatureBodySegment = part.GetComponent<CreatureBodySegment>();
            AttachablePart attachablePart = part.GetComponent<AttachablePart>();

            if (meshRenderer != null)
            {
                meshRenderer.enabled = false;
            }

            if (partCollider != null)
            {
                partCollider.enabled = false;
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
    }
}
