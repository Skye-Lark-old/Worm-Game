using multiplayer;
using TMPro;
using UnityEngine;

namespace InputHandling
{
    public class IPText : MonoBehaviour
    {
        [SerializeField]
        private TMP_InputField text;
    
    
        public void OnUpdate()
        {
            Network.targetAddress = text.text;
        }
    }
}
