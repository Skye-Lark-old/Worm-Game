using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using GameLoop;
using multiplayer;
using Player;
using PurrNet;
using PurrNet.Packing;
using PurrNet.Prediction;
using Unity.VisualScripting;
using UnityEngine.InputSystem;

namespace WormLeague
{
    public class WormLeague : NetworkBehaviour
    {
        #region Public Variables
        
        public WormLeagueUI wormLeagueUI;
        
        [HideInInspector] public Ball ball;
        public GameObject ballPrefab; 
        public Vector3 ballSpawnPoint = new Vector3(0f, 2f, 3f);

        public int teamRedScore = 0;
        public int teamBlueScore = 0;

        public List<GameObject> spawnPoints;
        public List<GameObject> redSpawnPoints;
        public List<GameObject> blueSpawnPoints;
        
        private PredictionManager predictionManager;
        private PredictedObjectID? ballId;
        
        #endregion
        
        #region Private Variables
        
        private List<PlayerID> teamBlue = new();
        private List<PlayerID> teamRed = new();
        
        #endregion
        
        #region Built-In Methods
    
        void Start()
        {
            if (LoadingScreenManager.instance != null)
            {
                LoadingScreenManager.LoadingScreenForSelf(false);
                if (isServer) LoadingScreenManager.LoadingScreenForAll(false);
            }
            
            var nm = NetworkManager.main;
            if (nm != null)
            {
                nm.Subscribe<SpawnPointPacket>(OnSpawnPointPacket, false);   
                nm.Subscribe<SpawnPointRequest>(OnSpawnPointRequest, true);  
                nm.SendToServer(new SpawnPointRequest());
            }

            StartCoroutine(StartWhenServerReady());
        }
        
        private IEnumerator StartWhenServerReady()
        {
            while (true)
            {
                if (IsServerNow)
                {
                    predictionManager = FindFirstObjectByType<PredictionManager>();
                    if (predictionManager != null && predictionManager.hierarchy != null) break;
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }

            AssignPlayerTeams();
            AssignPlayerSpawnPoints();
            SpawnBall();
        }
        
        public struct SpawnPointPacket : IPackedAuto
        {
            public PlayerID player;
            public Vector3 position;
            public Quaternion rotation;
        }

        public struct SpawnPointRequest : IPackedAuto { public bool Unused; }

        private readonly Dictionary<PlayerID, (Vector3 pos, Quaternion rot)> assignedSpawns = new();

        private void Update()
        {
            if (!Input.GetKey(KeyCode.B)) return;
            Ball b = GetBall();
            if (b != null) b.transform.position = new Vector3(0f, 1f, 3f);
        }

        public void OnDestroy()
        {
            var nm = NetworkManager.main;
            if (nm != null)
            {
                nm.Unsubscribe<SpawnPointPacket>(OnSpawnPointPacket, false);
                nm.Unsubscribe<SpawnPointRequest>(OnSpawnPointRequest, true);
            }
            
            if (ballId != null && predictionManager != null && predictionManager.hierarchy != null)
                predictionManager.hierarchy.Delete(ballId.Value);

            GameOver();
        }

        #endregion
        
        #region Public Methods

        public void OnGoalScored(string team)
        {
            if (!IsServerNow) return;

            Ball b = GetBall();
            if (b == null)
            {
                Debug.LogWarning("[Goal] ball reference is null on the server: spawn failed or the Ball component was destroyed");
                return;
            }

            b.Reset();  

            var manager = NetworkManager.main;
            if (manager == null) { Debug.LogWarning("[Goal] NetworkManager.main is null"); return; }

            var scorer = b.LastTouchingPlayer;
            if (scorer == null)
            {
                Debug.LogWarning("[Goal] no last-touching player; ball reset, no score awarded (is Ball tracking touches?)");
                return;
            }

            if (!PlayerRegister.Players.TryGetValue(scorer.playerID, out PlayerRegister.PlayerData scoringPlayer))
            {
                Debug.LogWarning($"Goal: scorer {scorer.playerID} not in PlayerRegister. Keys: {string.Join(", ", PlayerRegister.Players.Keys)}");
                return;
            }

            if (team == "blue" || team == "red")
            {
                WormLeagueUI.GoalScoredPacket packet;
                packet.playerName = scoringPlayer.Name;
                packet.goalName = team == "blue" ? "red" : "blue";
                manager.SendToAll(packet);
            }

            b.Reset();

            if (string.IsNullOrEmpty(scoringPlayer.Name))
                scoringPlayer.Name = $"Player {scorer.playerID}";

            scoringPlayer.PlayerID = scorer.playerID;
            scoringPlayer.Score += 1;

            PlayerRegister.Players[scorer.playerID] = scoringPlayer;
            manager.SendToAll(scoringPlayer);
        }
        public void GameOver()
        {
            if (teamRedScore > teamBlueScore)
            {
                foreach (PlayerID player in teamRed)
                {
                    PlayerRegister.PlayerData playerData = PlayerRegister.Players[player];
                    playerData.Score += 10;
                    PlayerRegister.Players[playerData.PlayerID] = playerData;
                    Network.instance.manager.SendToAll(playerData);
                    
                    
                }
            }
            else if (teamRedScore < teamBlueScore)
            {
                foreach (PlayerID player in teamBlue)
                {
                    PlayerRegister.PlayerData playerData = PlayerRegister.Players[player];
                    playerData.Score += 10;
                    PlayerRegister.Players[playerData.PlayerID] = playerData;
                    Network.instance.manager.SendToAll(playerData);
                    
                }
            }
            else
            {
                foreach (PlayerID player in teamBlue)
                {
                    if(!PlayerRegister.Players.TryGetValue(player, out var playerData))continue;
                    
                    playerData.Score += 5;
                    PlayerRegister.Players[playerData.PlayerID] = playerData;
                    Network.instance.manager.SendToAll(playerData);
                    
                }
                foreach (PlayerID player in teamRed)
                {
                    if(!PlayerRegister.Players.TryGetValue(player, out var playerData))continue;
                    
                    playerData.Score += 5;
                    PlayerRegister.Players[playerData.PlayerID] = playerData;
                    Network.instance.manager.SendToAll(playerData);
                    
                }
            }
            PlayerRegister.ClearPlayerTeams();
        }
        
        #endregion
        
        #region Private Methods
        
        private void SpawnBall()
        {
            if (ballPrefab == null) { Debug.LogError("[WormLeague] ballPrefab is not assigned"); return; }
            if (ballId != null) return;   // already spawned

            ballId = predictionManager.hierarchy.Create(ballPrefab, ballSpawnPoint, Quaternion.identity);
            if (ballId == null)
            {
                Debug.LogError("[WormLeague] ball create failed (is the prefab in the PredictedPrefabs list?)");
                return;
            }
            
            GetBall(); 
            
            if (ball == null) Debug.LogError("[WormLeague] spawned ball has no Ball component. Check that Ball.Start() isn't destroying itself.");
        }
        
        private bool IsServerNow => NetworkManager.main != null && NetworkManager.main.isServer;

        private Ball GetBall()
        {
            if (ball != null) return ball;
            if (ballId == null || predictionManager == null) return null;
            GameObject go = predictionManager.hierarchy.GetGameObject(ballId.Value);
            if (go == null) return null;
            ball = go.GetComponent<Ball>();
            return ball;
        }

        private static int pointer;
        
        private void OnSpawnPointRequest(PlayerID sender, SpawnPointRequest req, bool asServer)
        {
            if (!asServer) return;
            if (assignedSpawns.TryGetValue(sender, out var s))
                NetworkManager.main.SendToAll(new SpawnPointPacket { player = sender, position = s.pos, rotation = s.rot });
        }

        private void OnSpawnPointPacket(PlayerID sender, SpawnPointPacket p, bool asServer)
        {
            if (asServer) return;
            Debug.Log($"[Spawn recv] for={p.player} local={NetworkManager.main.localPlayer} pos={p.position} rot={p.rotation.eulerAngles}");
            if (p.player != NetworkManager.main.localPlayer) return;
            if (LocalPlayer.Instance == null) return;
            LocalPlayer.Instance.GetComponent<PlayerSpawning>().SetSpawnPoint(p.position, p.rotation);
        }
    
        private void AssignPlayerTeams()
        {
            if(!isServer||!isHost) return;
            
            //currently this always assigns the first random player to team red, so worm is always red with 1 player
            List<PlayerID> players = new List<PlayerID>(PlayerRegister.Players.Keys.AsReadOnlyList());
            while (players.Count > 0)
            {
                int random =  Random.Range(0, players.Count);
                teamRed.Add(players[random]);
                {
                    PlayerRegister.PlayerData playerData = PlayerRegister.Players[players[random]];
                    playerData.Team = PlayerRegister.Team.Red;
                    PlayerRegister.Players[players[random]] = playerData;
                    Network.instance.manager.SendToServer<PlayerRegister.PlayerData>(playerData);
                }

                players.RemoveAt(random);
                if (players.Count > 0)
                {
                    random =  Random.Range(0, players.Count);
                    teamBlue.Add(players[random]);
                    {
                        PlayerRegister.PlayerData playerData = PlayerRegister.Players[players[random]];
                        playerData.Team = PlayerRegister.Team.Blue;
                        PlayerRegister.Players[players[random]] = playerData;
                        Network.instance.manager.SendToServer<PlayerRegister.PlayerData>(playerData);
                        print(playerData.Name +" is on "+playerData.Team);
                    }
                    
                    players.RemoveAt(random);
                }
            }
            
        }
        
        private void AssignPlayerSpawnPoints()
        {
            //TODO: improve logic because the double for loop feels gross
            if (!isServer) return;
            
            List<Player.Player> playerObjects = new List<Player.Player>(FindObjectsByType<Player.Player>(FindObjectsSortMode.None));

            List<PlayerID> teamRedCopy = new List<PlayerID>(teamRed);
            foreach(GameObject redSpawnPoint in redSpawnPoints)
            {
                if (teamRedCopy.Count == 0) break;
    
                int random = Random.Range(0, teamRedCopy.Count);
                PlayerID randomPlayer = teamRedCopy[random];
                teamRedCopy.RemoveAt(random);
                
                foreach (Player.Player player in playerObjects)
                {
                    if (player.owner == randomPlayer)
                    {
                        AssignSpawn(randomPlayer, player, redSpawnPoint);
                    }
                }
            }
            
            List<PlayerID> teamBlueCopy = new List<PlayerID>(teamBlue);
            foreach(GameObject blueSpawnPoint in blueSpawnPoints)
            {
                if (teamBlueCopy.Count == 0) break;
    
                int random = Random.Range(0, teamBlueCopy.Count);
                PlayerID randomPlayer = teamBlueCopy[random];
                teamBlueCopy.RemoveAt(random);
                
                foreach (Player.Player player in playerObjects)
                {
                    if (player.owner == randomPlayer)
                    {
                        AssignSpawn(randomPlayer, player, blueSpawnPoint);
                    }
                }
            }
        }
        
        private void AssignSpawn(PlayerID id, Player.Player player, GameObject point)
        {
            player.GetComponent<PlayerSpawning>().SetSpawnPoint(point.transform.position, point.transform.rotation); 
            assignedSpawns[id] = (point.transform.position, point.transform.rotation);
            NetworkManager.main.SendToAll(new SpawnPointPacket
                { player = id, position = point.transform.position, rotation = point.transform.rotation });
        }
        
        #endregion
    }
}
