using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Event-driven audio: positional one-shots at the ball/player with pitch
    /// scaled by impact speed. Subscribes to GameEvents only — gameplay never
    /// references audio.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        public BallController ball;
        public PlayerController player;

        AudioClip _bounce, _rim, _board, _swish, _catch, _step, _land, _blip;
        AudioSource _ballSrc, _playerSrc, _uiSrc;

        void Start()
        {
            _bounce = AudioSynth.Bounce();
            _rim = AudioSynth.RimClank();
            _board = AudioSynth.BoardThud();
            _swish = AudioSynth.Swish();
            _catch = AudioSynth.CatchThump();
            _step = AudioSynth.Footstep();
            _land = AudioSynth.Landing();
            _blip = AudioSynth.Blip();

            _ballSrc = MakeSource(ball != null ? ball.gameObject : gameObject, true);
            _playerSrc = MakeSource(player != null ? player.gameObject : gameObject, false);
            _uiSrc = MakeSource(gameObject, false);

            GameEvents.Bounce += OnBounce;
            GameEvents.Scored += OnScored;
            GameEvents.Grabbed += OnGrabbed;
            GameEvents.Stolen += OnStolen;
            GameEvents.Footstep += OnFootstep;
            GameEvents.Landed += OnLanded;
            GameEvents.Respawned += OnRespawned;
        }

        void OnDestroy()
        {
            GameEvents.Bounce -= OnBounce;
            GameEvents.Scored -= OnScored;
            GameEvents.Grabbed -= OnGrabbed;
            GameEvents.Stolen -= OnStolen;
            GameEvents.Footstep -= OnFootstep;
            GameEvents.Landed -= OnLanded;
            GameEvents.Respawned -= OnRespawned;
        }

        static AudioSource MakeSource(GameObject host, bool spatial)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.minDistance = 3f;
            src.maxDistance = 45f;
            src.rolloffMode = AudioRolloffMode.Linear;
            return src;
        }

        float Master => GameConfig.I.audio.masterVolume;

        void OnBounce(float speed, SurfaceKind surface)
        {
            var a = GameConfig.I.audio;
            float gain = Mathf.Min(1f, speed / a.bounceRefSpeed) * Master;
            switch (surface)
            {
                case SurfaceKind.Floor:
                    _ballSrc.pitch = a.bounceMinPitch + speed * a.bouncePitchPerSpeed;
                    _ballSrc.PlayOneShot(_bounce, gain);
                    break;
                case SurfaceKind.Rim:
                    _ballSrc.pitch = Random.Range(0.96f, 1.04f);
                    _ballSrc.PlayOneShot(_rim, gain);
                    break;
                case SurfaceKind.Backboard:
                    _ballSrc.pitch = 1f;
                    _ballSrc.PlayOneShot(_board, gain);
                    break;
                case SurfaceKind.Body:
                    _ballSrc.pitch = 0.8f;
                    _ballSrc.PlayOneShot(_catch, gain * 0.4f);
                    break;
            }
        }

        void OnScored(int pts, bool swish, string by)
        {
            _uiSrc.pitch = swish ? 1f : 0.85f;
            _uiSrc.PlayOneShot(_swish, GameConfig.I.audio.swishVolume * (swish ? 1f : 0.45f) * Master);
        }

        void OnGrabbed(string holder)
        {
            _ballSrc.pitch = 1f;
            _ballSrc.PlayOneShot(_catch, 0.7f * Master);
        }

        void OnStolen(string from, string by)
        {
            _ballSrc.pitch = 1.15f;
            _ballSrc.PlayOneShot(_catch, 0.8f * Master);
        }

        void OnFootstep(float speed)
        {
            _playerSrc.pitch = Random.Range(0.92f, 1.08f) * Mathf.Lerp(0.95f, 1.15f, speed / 7f);
            _playerSrc.PlayOneShot(_step, GameConfig.I.audio.footstepVolume * Master);
        }

        void OnLanded(float speed)
        {
            _playerSrc.pitch = 1f;
            _playerSrc.PlayOneShot(_land, Mathf.Min(1f, speed / 8f) * Master);
        }

        void OnRespawned(Vector3 _)
        {
            _uiSrc.pitch = 1f;
            _uiSrc.PlayOneShot(_blip, 0.25f * Master);
        }
    }
}
