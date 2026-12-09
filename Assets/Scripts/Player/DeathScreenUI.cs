using System;
using GameLoop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Player
{
    public class DeathScreenUI : MonoBehaviour
    {
        public GameObject deathText;
        public TextMeshProUGUI respawnText;

        private bool isEnabled;
        
        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Update()
        {
            if (isEnabled)
            {
                respawnText.text = "Respawning in " + (int)LocalPlayer.Instance.playerDeadInGameState.currentState.DeadPartTimer;
            }
        }

        public void EnableDeathUI()
        {
            deathText.SetActive(true);
            respawnText.gameObject.SetActive(true);
            GetComponent<Image>().color = new Color32(255, 0, 0, 15);
            isEnabled = true;
        }

        public void DisableDeathUI()
        {
            deathText.SetActive(false);
            respawnText.gameObject.SetActive(false);
            GetComponent<Image>().color = new Color(255,0, 0,0);
            isEnabled = false;
        }
    
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!GameSceneList.IsSceneAGameScene(scene.name))
            {
                Destroy(gameObject);
            }
        }
    }
}
