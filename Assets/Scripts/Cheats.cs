using Player;
using UnityEngine;
using WormLeague;

public class Cheats : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.K))
        {
            LocalPlayer.Instance.TakeDamage(LocalPlayer.Instance.maxPlayerHealth * 2);
        }

        if (Input.GetKey(KeyCode.B))
        {
            WormLeague.WormLeague wormLeague = FindAnyObjectByType<WormLeague.WormLeague>();
            if (wormLeague != null)
            {
                Ball b = wormLeague.GetBall();
                if (b != null) b.transform.position = new Vector3(0f, 1f, 3f);
            }
        }
    }
}
