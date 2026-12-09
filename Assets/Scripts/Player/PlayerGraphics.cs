using System.Collections;
using System.Collections.Generic;
using CreatureBuilder;
using GameLoop;
using Graphics;
using Player.PlayerStates;
using PurrNet;
using UnityEngine;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEngine.SceneManagement;

namespace Player
{
    public class PlayerGraphics : MonoBehaviour
    {
        public TextMeshPro usernameText;
        
        private Camera mainCamera;
        private HighlightOutline playerOutline;
        
        private WormRenderer wormRenderer;
        private Color? teamColor;
        
        private Player player;
        private CinemachineImpulseSource screenShakeImpulseSource;
        void Awake() => player = GetComponent<Player>();
        
        void Start()
        {
            //SceneManager.sceneLoaded += OnSceneLoaded;
            
            screenShakeImpulseSource = gameObject.GetComponent<CinemachineImpulseSource>();
            if (GameSceneList.IsSceneAGameScene(SceneManager.GetActiveScene().name))
            {
                EnterGameScene();
            }
        }

        void Update()
        {
            UpdateBrokenTexture();
        }

        private void UpdateBrokenTexture()
        {
            float healthPercentage = Mathf.Clamp01(player.currentState.Health / player.maxPlayerHealth);

            Material brokenTexture = wormRenderer.wormMeshObject.GetComponent<MeshRenderer>().materials[1];
            Color brokenColor = brokenTexture.color;
            brokenColor.a = 1f - healthPercentage;
            brokenTexture.color = brokenColor;
        }

        void OnEnable()
        {
            wormRenderer = GetComponent<WormRenderer>();
            wormRenderer.OnMeshReady += ApplyOutline;

            GetComponent<Player>().OnPlayerTeamChanged += HandleTeamChanged;
            CinemachineCore.CameraUpdatedEvent.AddListener(OnCinemachineUpdate);
            SceneManager.sceneLoaded += OnSceneLoaded;

            GetComponent<PlayerDeadInGameState>().OnWormDeath += OnPlayerDeath;
            GetComponent<PlayerSpawning>().OnWormRespawn += OnWormRespawn;
        }

        void OnDisable()
        {
            if (wormRenderer != null) wormRenderer.OnMeshReady -= ApplyOutline;

            GetComponent<Player>().OnPlayerTeamChanged -= HandleTeamChanged;
            CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCinemachineUpdate);
            SceneManager.sceneLoaded -= OnSceneLoaded;

            GetComponent<PlayerDeadInGameState>().OnWormDeath -= OnPlayerDeath;
            GetComponent<PlayerSpawning>().OnWormRespawn -= OnWormRespawn;
        }
        
        public void ApplyHeadbuttScreenShake(Vector3 velocity)
        {
            velocity *= GameParameters.HeadButtScreenShakeMultiplier;
            velocity = velocity.normalized * Mathf.Min(velocity.magnitude, GameParameters.MaxHeadbuttScreenShake);
            screenShakeImpulseSource.GenerateImpulseWithVelocity(velocity);
        }

        private void OnPlayerDeath()
        {
            usernameText.enabled = false;
        }

        private void OnWormRespawn()
        {
            usernameText.enabled = true;
        }

        private void OnCinemachineUpdate(CinemachineBrain brain)
        {
            UsernameFaceCamera();
        }
        
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (GameSceneList.IsSceneAGameScene(scene.name))
            {
                EnterGameScene();
            }
            else
            {
                teamColor = null;
                if (playerOutline != null) playerOutline.RemoveHighlight();
                if (usernameText != null) usernameText.enabled = false;
            }
        }

        private void EnterGameScene()
        {

            if (mainCamera == null) mainCamera = Camera.main;

            StartCoroutine(SetUserNameTag());
        }

        IEnumerator SetUserNameTag()
        {
            yield return new WaitUntil(() => usernameText != null);
            usernameText.enabled = true;
            usernameText.text = "<mark=#000000aa>" + GetComponent<Player>().playerName + "</mark>";
        }

        private void UsernameFaceCamera()
        {
            if (mainCamera != null && usernameText != null)
            {
                usernameText.transform.forward = mainCamera.transform.forward;
            }
        }
        
        #region PlayerOutline

        private void HandleTeamChanged(string team)
        {
            teamColor = team == "Red" ? Color.red : team == "Blue" ? Color.blue : Color.white;
            ApplyOutline();   
        }
        
        private void ApplyOutline()
        {
            if (teamColor == null || wormRenderer == null || wormRenderer.wormMeshObject == null) return;
            
            if (playerOutline == null)
                playerOutline = wormRenderer.wormMeshObject.AddComponent<HighlightOutline>();

            playerOutline.HighlightPart(teamColor.Value, 0.1f);
        }
        
        #endregion
    }
}