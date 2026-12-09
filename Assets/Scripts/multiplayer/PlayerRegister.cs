using System;
using System.Collections.Generic;
using GameLobby;
using PurrNet;
using PurrNet.Packing;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

namespace multiplayer
{
    public class PlayerRegister : PurrMonoBehaviour
    {
        
        #region public variables
        
        public static readonly Dictionary<PlayerID, PlayerData> Players = new();
        public static readonly UnityEvent<PlayerID, bool> PlayerRegisterChanged = new();
        public static readonly UnityEvent PlayerRegistered = new();
        public static NetworkManager Manager { get; private set; }

        public static PlayerRegister instance;
        
        #endregion
        
        public enum Team : byte
        {
            None = 0,
            Red = 1,
            Blue = 2
        }
    
        public struct PlayerData : IPackedAuto
        {
            public string Name;
            public PlayerID PlayerID;
            public int ColorIndex;
            public ushort Score;
            public Team Team;
            public bool IsDisconected;
        }
        
        #region built in methods

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);   
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        
        public override void Subscribe(NetworkManager manager, bool asServer)
        {
            Manager = manager;
            manager.Subscribe<PlayerData>(OnPlayerDataRequest, asServer);
        }
        
        public override void Unsubscribe(NetworkManager manager, bool asServer)
        {
            manager.Unsubscribe<PlayerData>(OnPlayerDataRequest, asServer);
        }
    
        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                Players.Clear();       
            }
        }
        
        #endregion
        
        #region public methods
        
        public static void RemoveClient(PlayerID playerID, bool _)
        {
            PlayerData playerData = Players[playerID];
            playerData.IsDisconected = true;
            Players[playerID] = playerData;
        
            PlayerRegisterChanged.Invoke(playerID,false);
        }
    
        public static void RegisterClient(PlayerID playerID, bool firstJoin, bool _)
        {
            if(!Players.ContainsKey(playerID)) Players[playerID] = new PlayerData { ColorIndex = -1, PlayerID = playerID };
            PlayerData playerData = Players[playerID];
            playerData.IsDisconected = false;
            Players[playerID] = playerData;
    
            PlayerRegistered?.Invoke();
        }
        
        public static void ResetRegister()
        {
            if (Network.instance?.manager == null)return;
        
            Network.instance.manager.onPlayerJoined -= RegisterClient;
            Network.instance.manager.onPlayerLeft -= RemoveClient;
            Players.Clear();
        }

        public static void InitRegister()
        {
            if (Network.instance.manager == null)
            {
                Debug.LogError("Network manager is null! Can not initialize player register.");
                return;
            }
            Network.instance.manager.onPlayerJoined += RegisterClient;
            Network.instance.manager.onPlayerLeft += RemoveClient;
        }
    
        public static void ClearPlayerTeams()
        {
            List<PlayerID> keys = new List<PlayerID>(Players.Keys);
            foreach (PlayerID key in keys)
            {
                PlayerData playerData = Players[key];
                playerData.Team = Team.None;
                Players[key] = playerData;
            }

            if (Network.instance?.manager != null)
            {
                foreach (PlayerData playerData in Players.Values)
                {
                    Network.instance.manager.SendToAll(playerData);
                }
            }
        }
        
        public static Player.Player FindPlayerByID(PlayerID id)
        {
            foreach (Player.Player p in FindObjectsByType<Player.Player>(FindObjectsSortMode.None))
            {
                if (p.owner == id)
                    return p;
            }
            return null;
        }
        
        #endregion
        
        #region private methods

        private string FixUserName(string newName)
        {
            List<string> takenNames = new List<string>();
            foreach (PlayerData player in Players.Values)
            {
                takenNames.Add(player.Name);
            }
        
            newName ??= "Player";
            newName = System.Text.RegularExpressions.Regex.Replace(newName, "[^A-Za-z0-9_-]", "");
            if (newName.Length < 2 || newName.Length > 16) newName = "Player";
            while (takenNames.Contains(newName))
            {
                newName += (int)(Random.value*10);
                if (newName.Length < 2 || newName.Length > 16) newName = "Player";
            }
            return newName;
        }
        
        private void OnPlayerDataRequest(PlayerID playerID, PlayerData player, bool asServer)
        {
            if (String.IsNullOrEmpty(player.Name))
            {
                Debug.LogWarning("Player packet recived with no name!");
            }
            if (player.Score != 0)
            {
                Debug.LogWarning("Score found! "+player.Score+" "+player.Name);
            }
            if (asServer)
            {
                bool isUpdate = Players.ContainsKey(player.PlayerID) && !string.IsNullOrEmpty(Players[player.PlayerID].Name);

                if (!isUpdate)
                {
                    RejoinLogic(player.PlayerID, player.Name);
                    player.Name = FixUserName(player.Name);
                }
                
                RegisterPlayerData(player, player.PlayerID);
                
                foreach (var existingPlayer in Players)
                {
                    Network.instance.manager.SendToAll(existingPlayer.Value);
                }
            }
            else
            {
                RegisterPlayerData(player, player.PlayerID);
            }
        }

        private void RegisterPlayerData(PlayerData player, PlayerID playerID)
        {
            Players[player.PlayerID] = player;
            ColorUpdate(player);
            PlayerRegisterChanged.Invoke(playerID, true);
        }
        
        private static void RejoinLogic(PlayerID playerID, string newName)
        {
            List<KeyValuePair<PlayerID, PlayerData>> playerValues = Players.ToListPooled();
            for(int i = 0; i < playerValues.Count; i++)
            {
            
                if(!playerValues[i].Value.IsDisconected) continue;
                if (playerValues[i].Value.Name == newName)
                {
                    Players[playerID] = playerValues[i].Value;
                    Players.Remove(playerValues[i].Value.PlayerID);
                }
            }
        }
        
        private void ColorUpdate(PlayerData data)
        {
            
            Player.Player targetPlayer = FindPlayerByID(data.PlayerID);
            if (targetPlayer == null)
            {
                Debug.LogWarning($"OnColorUpdate: could not find Player object for {data.PlayerID}");
                return;
            }

            ColorSelection colorSelection = FindFirstObjectByType<ColorSelection>();
            if (colorSelection == null || data.ColorIndex < 0 || data.ColorIndex >= colorSelection.availableColors.Count)
                return;

            targetPlayer.SetColor(colorSelection.availableColors[data.ColorIndex].bodyMaterial, colorSelection.availableColors[data.ColorIndex].headMaterial, colorSelection.availableColors[data.ColorIndex].deadMaterial);
            
            Dictionary<int, PlayerID> taken = new Dictionary<int, PlayerID>();
            foreach (PlayerRegister.PlayerData player in PlayerRegister.Players.Values)
            {
                if (player.ColorIndex >= 0 && player.ColorIndex < colorSelection.availableColors.Count)
                {
                    taken.Add(player.ColorIndex, player.PlayerID);
                }
            }
            
            colorSelection.RefreshTakenColors(taken);
        }
        
        #endregion
    }
}
