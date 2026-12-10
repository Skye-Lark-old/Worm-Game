using Player;
using UnityEngine;

public class Cheats : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.K))
        {
            LocalPlayer.Instance.TakeDamage(LocalPlayer.Instance.maxPlayerHealth * 2);
        }
    }
}
