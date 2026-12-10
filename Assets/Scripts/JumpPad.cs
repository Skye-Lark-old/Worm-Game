using Unity.VisualScripting;
using UnityEngine;

public class JumpPad : MonoBehaviour
{
    void OnCollisionEnter(Collision collision)
    {
        collision.rigidbody.AddForce(GameParameters.JumpPadForce * (gameObject.transform.up));
    }       
}
