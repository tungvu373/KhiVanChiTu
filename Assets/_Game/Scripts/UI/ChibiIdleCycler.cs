using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Randomly cycles Idle / Idle2 / Idle3 on a Chibi 3D preview model without repeating the same clip back-to-back.
    /// Shared by Character Select and Character/Equipment 3D Preview Stage.
    /// </summary>
    public sealed class ChibiIdleCycler : MonoBehaviour
    {
        private static readonly string[] IdleStates = { "Idle", "Idle2", "Idle3" };

        private Animator _animator;
        private bool _pendingImmediatePlay;
        private int _currentIdx;
        private float _nextSwitchTimer = 7.5f;

        public string CurrentIdleState => IdleStates[_currentIdx];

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
            if (_animator == null) CacheAnimator();
            if (_animator == null || _animator.runtimeAnimatorController == null || !_animator.isActiveAndEnabled || !_animator.isInitialized)
                return;

            if (_pendingImmediatePlay)
            {
                _pendingImmediatePlay = false;
                PickAndPlayNext(immediate: true);
                return;
            }

            _nextSwitchTimer -= Time.unscaledDeltaTime;
            if (_nextSwitchTimer <= 0f)
                PickAndPlayNext(immediate: false);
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

            // Pick a different available Idle state so the 3D preview feels alive
            int candidate = immediate ? 0 : (_currentIdx + Random.Range(1, IdleStates.Length)) % IdleStates.Length;
            int hash = Animator.StringToHash(IdleStates[candidate]);
            if (!_animator.HasState(0, hash))
            {
                candidate = 0;
                hash = Animator.StringToHash(IdleStates[0]);
            }
            _currentIdx = candidate;
            _nextSwitchTimer = Random.Range(6.8f, 9.6f);

            if (_animator.HasState(0, hash))
            {
                if (immediate)
                    _animator.Play(hash, 0, 0f);
                else
                    _animator.CrossFadeInFixedTime(hash, 0.28f, 0, 0f);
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
