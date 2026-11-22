using System.Collections.Generic;
using UnityEngine;

namespace GameLoop
{
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager instance; 

        private Dictionary<string, int> previousScores = new Dictionary<string, int>();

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

        public int GetPreviousScore(string playerName)
        {
            if (previousScores.TryGetValue(playerName, out int score))
                return score;

            return 0;
        }

        public void SetScore(string playerName, int score)
        {
            previousScores[playerName] = score;
        }
    }
}