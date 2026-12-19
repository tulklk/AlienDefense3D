using AlienDefense.Audio;
using UnityEngine;

namespace AlienDefense.Towers
{
    /// <summary>A tower's sound: its attack plays on TowerAttackController.FiredFromMuzzle (the exact frame the shot really
    /// leaves - multi-barrel volleys collapse into one sound per MinInterval), its impact when one of its projectiles
    /// lands (ProjectileController asks the shooter for this component). Added by BattleAudioDirector when the tower is
    /// built; presentation only - never touches damage, cooldowns or targeting.</summary>
    public sealed class TowerAudioEmitter : MonoBehaviour
    {
        private GalacticAudio _audio;
        private TowerAudioProfile _profile;
        private TowerAttackController _attack;
        private float _lastAttack = float.NegativeInfinity;

        public TowerAudioProfile Profile => _profile;

        public void Initialize(GalacticAudio audio, TowerAudioProfile profile)
        {
            Unsubscribe();
            _audio = audio;
            _profile = profile;
            _attack = GetComponentInChildren<TowerAttackController>(true);
            if (_attack != null) _attack.FiredFromMuzzle += HandleFired;
        }

        private void HandleFired(Transform muzzle)
        {
            if (_audio == null || _profile == null || string.IsNullOrEmpty(_profile.Attack)) return;
            float now = Time.unscaledTime;
            if (now - _lastAttack < _profile.MinInterval) return;
            _lastAttack = now;
            _audio.PlayAt(_profile.Attack, muzzle != null ? muzzle.position : transform.position);
        }

        /// <summary>Called by a projectile of this tower once its hit has resolved.</summary>
        public void OnImpact(Vector3 position)
        {
            if (_audio != null && _profile != null && !string.IsNullOrEmpty(_profile.Impact)) _audio.PlayAt(_profile.Impact, position);
        }

        private void Unsubscribe()
        {
            if (_attack != null) _attack.FiredFromMuzzle -= HandleFired;
            _attack = null;
        }

        private void OnDestroy() => Unsubscribe();
    }
}
