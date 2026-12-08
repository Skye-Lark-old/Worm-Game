using PurrNet;
using UnityEngine;

namespace Player
{
    public class PlayerNetwork : NetworkBehaviour
    {
        [SerializeField] private global::Player.Player player;

        public void RequestDeath() => ServerSideDeath();

        [ServerRpc(requireOwnership: true)]
        private void ServerSideDeath() => ObserversSideDeath();

        [ObserversRpc(runLocally: true)]
        private void ObserversSideDeath() => player.playerDeadInGameState.HandleDeathObservers();

        [ObserversRpc(runLocally: true)]
        public void ObserversOnTakeDamage(HitInfo hitInfo) => player.RaiseTakeDamage(hitInfo);
    }
}