using UnityEngine;

namespace Seamkeep.Player
{
    /// <summary>
    /// Zero-GC OnAnimatorIK relay attached to the SK_SeamDoll Animator GameObject.
    /// Unity only invokes OnAnimatorIK on MonoBehaviours sharing the Animator's GameObject;
    /// this relay forwards callbacks cleanly to SeamDollAnimatorBridge on Player_SeamDoll.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class SeamDollAnimatorIKRelay : MonoBehaviour
    {
        private SeamDollAnimatorBridge _bridge;

        public void Bind(SeamDollAnimatorBridge bridge)
        {
            _bridge = bridge;
        }

        private void Awake()
        {
            if (_bridge == null)
            {
                _bridge = GetComponentInParent<SeamDollAnimatorBridge>();
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_bridge == null)
            {
                _bridge = GetComponentInParent<SeamDollAnimatorBridge>();
            }

            if (_bridge != null)
            {
                _bridge.ProcessAnimatorIK(layerIndex);
            }
        }
    }
}
