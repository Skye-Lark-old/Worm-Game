using System;
using System.Collections;
using System.Collections.Generic;
using multiplayer;
using Player;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Packing;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace GameLoop
{
    public class GameLoop : MonoBehaviour
    {
        #region Public variables

        [Header("Public Variables")] 
        
        public static GameLoop instance;
        public bool IsGameLoopRunning { get; private set; }
        public List<Player.Player> players;
        public List<GameObject> partCards = new List<GameObject>();
        public static List<GameObject> partCardsStatic;

        public static GameLoopTimeSyncer gameLoopTimer;

        #endregion

        #region Modifiable Loop Settings

        [Header("modifiable game loop settings")]

        private int numberOfRounds;
        private int numberOfPartsPerRound;
        public static int timePerPartSelection;
        private int timePerCreatureBuilding;
        private int timePerMinigame;
        private int timeForLeaderboard;
        private bool skipCreatureBuilding1StRound = false;

        #endregion

        #region Private Variables

        private Coroutine gameLoop;
        private WormGameSceneSwitcher sceneSwitcher;
        private bool sceneReady = false;
        
        private bool EndOfRound = false;

        #endregion

        #region Built-In Methods

        private void Awake()
        {
            partCardsStatic = partCards;
            gameLoopTimer = new GameObject("Timer").AddComponent<GameLoopTimeSyncer>();

            // Guard against Network.instance not being ready yet
            if (Network.instance == null || Network.instance.manager == null)
            {
                Debug.LogWarning("GameLoop awoke before Network was ready — deferring setup.");
                StartCoroutine(DeferredAwake());
                return;
            }

            InitializeGameLoop();
        }

        private void Start()
        {
            sceneSwitcher = gameObject.GetComponent<WormGameSceneSwitcher>();
            sceneSwitcher.OnSceneLoaded += HandleSceneLoaded;
            SetDefaultGameLoopSettings();
        }

        #endregion

        #region Public Methods

        public void Reset()
        {
            if (gameLoop == null) return;

            StopCoroutine(gameLoop);
            StopAllCoroutines();

            gameLoopTimer.TimeLeftInScene = 0;
            IsGameLoopRunning = false;
            sceneReady = false;

            foreach (Player.Player player in players)
            {
                player.ResetPlayer();
            }
        }

        public void StartGame()
        {
            IsGameLoopRunning = true;
            gameLoop = StartCoroutine(RunGameLoop());
        }
        
        public void StartCreatureBuildingCoroutine()
        {
            StartCoroutine(StartCreatureBuilding());
        }

        #endregion

        #region Private Methods

        private void HandleSceneLoaded()
        {
            sceneReady = true;
        }

        private void SetDefaultGameLoopSettings()
        {
            numberOfRounds = GameParameters.DefaultNumberOfRounds;
            numberOfPartsPerRound = GameParameters.DefaultNumberOfPartsPerRound;
            timePerPartSelection = GameParameters.DefaultTimePerPartSelection;
            timePerCreatureBuilding = GameParameters.DefaultTimePerCreatureBuilding;
            timePerMinigame = GameParameters.DefaultTimePerMinigame;
            timeForLeaderboard = GameParameters.TimeForLeaderboard;
        }
        
        private IEnumerator DeferredAwake()
        {
            yield return new WaitUntil(() => Network.instance != null && Network.instance.manager != null);
            InitializeGameLoop();
        }

        private void InitializeGameLoop()
        {
            if (!Network.instance.manager.isServer && !Network.instance.manager.isHost)
            {
                Destroy(gameObject);
                return;
            }

            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(this);
            }
        }

        #endregion

        #region Game Loop Logic

        private IEnumerator RunGameLoop()
        {
            for (int i = 0; i < numberOfRounds; i++)
            {
                if (!skipCreatureBuilding1StRound || (i > 0))
                {
                    yield return StartCoroutine(RunPartSelectionAndCreatureBuilding());
                    yield return new WaitUntil(() => EndOfRound);
                    EndOfRound = false;
                }
            }

            Network.instance.manager.sceneModule.LoadSceneAsync("GameEndScene");
        }

        private IEnumerator RunPartSelectionAndCreatureBuilding()
        {
            sceneReady = false;
            yield return Network.instance.manager.sceneModule.LoadSceneAsync("PartSelectionScene");
        }

        public IEnumerator StartCreatureBuilding()
        {
            
            gameLoopTimer.TimeLeftInScene = 0;
            Network.instance.manager.sceneModule.LoadSceneAsync("CreatureBuilderScene");
            
            yield return StartCoroutine(gameLoopTimer.Timer(timePerCreatureBuilding));
            
            LoadingScreenManager.LoadingScreenForAll(true);
            CreatureBuilder.CreatureBuilder creatureBuilder = GameObject.Find("CreatureBuilder").GetComponent<CreatureBuilder.CreatureBuilder>();
            
            yield return StartCoroutine(StartMinigame());
            
        }

        private IEnumerator StartMinigame()
        {
            Debug.Log("Loading game scene");
            Network.instance.manager.sceneModule.LoadSceneAsync(GameSceneList.GetRandomGameScene());

            yield return StartCoroutine(gameLoopTimer.Timer(timePerMinigame));

            Network.instance.manager.sceneModule.LoadSceneAsync("LeaderboardScene");
            yield return StartCoroutine(gameLoopTimer.Timer(timeForLeaderboard));
            EndOfRound = true;
        }

        #endregion
    }
}