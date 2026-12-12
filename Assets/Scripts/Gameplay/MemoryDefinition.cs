using UnityEngine;

namespace TCT.Gameplay
{
    [CreateAssetMenu(menuName = "TCT/Memory")]
    public sealed class MemoryDefinition : ScriptableObject
    {
        [Tooltip("Stable save ID and prefix for the .title and .text entries in the UI table.")]
        public string id;
        public Texture2D artwork;
    }
}
