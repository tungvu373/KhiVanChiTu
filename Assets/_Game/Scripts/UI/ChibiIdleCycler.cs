using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Randomly cycles Idle / Idle2 / Idle3 on a Chibi 3D preview model without repeating the same clip back-to-back.
    /// Shared by Character Select and Equipment 3D Preview Stage.
    /// </summary>
    public sealed class ChibiIdleCycler : MonoBehaviour
    {
        private static readonly string[] IdleStates = { "Idle" };

        private Animator _animator;
        private bool _pendingImmediatePlay;

        public string CurrentIdleState => IdleStates[0];

        private void Awake()
        {
            CacheAnimator();
        }

        private void OnEnable()
        {
            CacheAnimator();
            PickAndPlayNext(immediate: true);
        }

        private void Update()
        {
            if (!_pendingImmediatePlay) return;
            if (_animator == null) CacheAnimator();
            if (_animator == null || _animator.runtimeAnimatorController == null || !_animator.isActiveAndEnabled || !_animator.isInitialized)
                return;
            _pendingImmediatePlay = false;
            PickAndPlayNext(immediate: true);
        }

        public void PickAndPlayNext(bool immediate)
        {
            if (_animator == null) CacheAnimator();
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            if (!_animator.isActiveAndEnabled || !_animator.isInitialized)
            {
                _pendingImmediatePlay = true;
                return;
            }

            int hash = Animator.StringToHash(IdleStates[0]);
            if (_animator.HasState(0, hash))
            {
                if (immediate)
                    _animator.Play(hash, 0, 0f);
                else
                    _animator.CrossFadeInFixedTime(hash, 0.18f, 0, 0f);
            }
        }

        private void CacheAnimator()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.enabled = true;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.applyRootMotion = false;
        }
    }
}
