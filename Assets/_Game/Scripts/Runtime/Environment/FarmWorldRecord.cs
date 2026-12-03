using UnityEngine;

namespace AlienDefense.Environment
{
    /// <summary>Bookkeeping left by the Level 02 farm world builder on its root: the original scenery (trees,
    /// bushes, rocks) it switched off under the new fields and yards, so a rebuild or a removal can switch exactly
    /// those back on. No runtime behaviour.</summary>
    public sealed class FarmWorldRecord : MonoBehaviour
    {
        [SerializeField]
        private GameObject[] _hiddenScenery = new GameObject[0];

        public GameObject[] HiddenScenery
        {
            get => _hiddenScenery;
            set => _hiddenScenery = value ?? new GameObject[0];
        }
    }
}
