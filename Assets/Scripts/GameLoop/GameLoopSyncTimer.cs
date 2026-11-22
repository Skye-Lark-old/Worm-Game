using System.Collections;
using multiplayer;
using PurrNet;
using PurrNet.Packing;
using UnityEngine;
using UnityEngine.Events;

namespace GameLoop
{
    public class GameLoopTimeSyncer : PurrMonoBehaviour
    {
        public float TimeLeftInScene;
        public UnityEvent TimeExpired = new UnityEvent();
        
        private float ServerTime;
        
        public struct TimePacket : IPackedAuto
        {
            public float time;
        }

        void Start()
        {
            DontDestroyOnLoad(this);
            StartCoroutine(SendTimePacket());
        }
        
        public override void Subscribe(NetworkManager manager, bool asServer)
        {
            manager.Subscribe<TimePacket>(SyncClock, asServer);
        }

        public override void Unsubscribe(NetworkManager manager, bool asServer)
        {
            manager.Unsubscribe<TimePacket>(SyncClock, asServer);
        }

        public IEnumerator SendTimePacket()
        {
            while (true)
            {
                yield return new WaitForSeconds(0.1f);
                if (Network.instance != null)
                {
                    Network.instance.manager.SendToAll<TimePacket>(new TimePacket { time = ServerTime });
                    yield return new WaitUntil(() => ServerTime > 0);
                }
            }
        }

        public IEnumerator Timer(float time)
        {
            if (Network.instance.manager.isServer || Network.instance.manager.isHost)
            {
                ServerTime = time;
                while (ServerTime > 0)
                {
                    ServerTime -= Time.deltaTime;
                    yield return null;
                }

                ServerTime = -1;
            }
        }

        public void Skip()
        {
            ServerTime = 1;
        }

        private void SyncClock(PlayerID playerID, TimePacket timePacket, bool asServer)
        {
            TimeLeftInScene = timePacket.time;
            if(timePacket.time < 0)TimeExpired.Invoke();
        }
    }
}
