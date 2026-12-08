using UnityEngine;
using UnityEngine.UI;

namespace Player
{
    public class PlayerHealthBar : MonoBehaviour
    {
        public Slider slider;
        public Player player;
        
        void Start()
        {
            slider.maxValue = player.maxPlayerHealth;
            slider.value = player.currentState.health;
            player = LocalPlayer.Instance;
            LocalPlayer.OnLocalPlayerReady += OnLocalPlayerReady;
        }
        
        void Update()
        {
            if (player != null)
            {
                slider.value = player.currentState.health;
            }
        }

        private void OnLocalPlayerReady()
        {
            player = LocalPlayer.Instance;
        }
    }
}
