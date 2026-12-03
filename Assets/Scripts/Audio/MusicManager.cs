using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    public class MusicManager : MonoBehaviour
    {
        public enum MusicState
        {
            None = 0,
            Menu = 1,
            Ambient = 2,
            Ending = 3,
            Custom = 4
        }

        [Serializable]
        public class NamedMusicPlaylist
        {
            public string id;
            public List<AudioClip> tracks = new List<AudioClip>();
            public bool loopTrack;
            public bool shuffle = true;
            public float minGapSeconds = 12f;
            public float maxGapSeconds = 35f;
        }

        public static MusicManager Instance { get; private set; }

        [Header("Core Tracks (4 Default Slots)")]
        [SerializeField] private AudioClip menuTheme;
        [SerializeField] private List<AudioClip> ambientTracks = new List<AudioClip> { null, null };
        [SerializeField] private AudioClip endingMusic;

        [Header("Ambient Scheduling")]
        [SerializeField] private float ambientInitialDelay = 4f;
        [SerializeField] private float ambientGapMin = 15f;
        [SerializeField] private float ambientGapMax = 45f;

        [Header("Crossfade & Volume")]
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.65f;
        [SerializeField] private float crossfadeDuration = 2.0f;

        [Header("Extendable Custom Playlists")]
        [SerializeField] private List<NamedMusicPlaylist> customPlaylists = new List<NamedMusicPlaylist>();

        private AudioSource _sourceA;
        private AudioSource _sourceB;
        private bool _usingA = true;
        private float _fadeProgress = 1f;
        private float _activeFadeDuration = 2.0f;

        private MusicState _state = MusicState.None;
        private NamedMusicPlaylist _activeCustomPlaylist;
        private int _lastAmbientIndex = -1;
        private int _customSeqIndex;
        private float _nextTrackTimer = -1f;
        private bool _waitingForGap;

        public MusicState CurrentState => _state;
        public bool HasEndingMusic => endingMusic != null;
        public float MusicVolume
        {
            get => musicVolume;
            set => musicVolume = Mathf.Clamp01(value);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sourceA = CreateMusicSource("MusicSource_A");
            _sourceB = CreateMusicSource("MusicSource_B");
        }

        private void Start()
        {
            PlayMenuTheme();
        }

        private void Update()
        {
            UpdateCrossfade();
            UpdatePlaylistScheduler();
        }

        public void PlayMenuTheme()
        {
            _state = MusicState.Menu;
            _activeCustomPlaylist = null;
            _waitingForGap = false;
            _nextTrackTimer = -1f;

            if (menuTheme != null)
                CrossfadeToClip(menuTheme, loop: true);
            else
                StopMusic(crossfadeDuration);
        }

        public void StartAmbientMode()
        {
            _state = MusicState.Ambient;
            _activeCustomPlaylist = null;

            if (!HasAnyValidClip(ambientTracks))
            {
                StopMusic(crossfadeDuration);
                _waitingForGap = false;
                return;
            }

            _waitingForGap = true;
            _nextTrackTimer = Mathf.Max(0f, ambientInitialDelay);
        }

        public bool PlayEndingMusic()
        {
            if (endingMusic == null)
                return false;

            _state = MusicState.Ending;
            _activeCustomPlaylist = null;
            _waitingForGap = false;
            _nextTrackTimer = -1f;
            CrossfadeToClip(endingMusic, loop: false);
            return true;
        }

        public void PlayCustomPlaylist(string playlistId)
        {
            NamedMusicPlaylist found = FindPlaylist(playlistId);
            if (found == null)
                return;

            _state = MusicState.Custom;
            _activeCustomPlaylist = found;
            _customSeqIndex = 0;
            _waitingForGap = false;
            PlayNextFromList(found.tracks, found.shuffle, found.loopTrack, ref _lastAmbientIndex);
        }

        public void RegisterPlaylist(NamedMusicPlaylist playlist)
        {
            if (playlist == null || string.IsNullOrWhiteSpace(playlist.id))
                return;

            for (int i = 0; i < customPlaylists.Count; i++)
            {
                if (customPlaylists[i] != null && string.Equals(customPlaylists[i].id, playlist.id, StringComparison.OrdinalIgnoreCase))
                {
                    customPlaylists[i] = playlist;
                    return;
                }
            }
            customPlaylists.Add(playlist);
        }

        public void PlayOneShotTrack(AudioClip clip, bool loop = false)
        {
            if (clip == null)
                return;

            _state = MusicState.Custom;
            _activeCustomPlaylist = null;
            _waitingForGap = false;
            _nextTrackTimer = -1f;
            CrossfadeToClip(clip, loop);
        }

        public void StopMusic(float fadeOutSeconds = 1.5f)
        {
            _activeFadeDuration = Mathf.Max(0.05f, fadeOutSeconds);
            _fadeProgress = 0f;
            _usingA = !_usingA;

            AudioSource incoming = ActiveSource;
            incoming.Stop();
            incoming.clip = null;
            incoming.volume = 0f;
        }

        private AudioSource ActiveSource => _usingA ? _sourceA : _sourceB;
        private AudioSource OutgoingSource => _usingA ? _sourceB : _sourceA;

        private AudioSource CreateMusicSource(string goName)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = false;
            src.volume = 0f;
            return src;
        }

        private void CrossfadeToClip(AudioClip clip, bool loop)
        {
            if (clip == null)
                return;

            if (ActiveSource.isPlaying && ActiveSource.clip == clip)
            {
                ActiveSource.loop = loop;
                return;
            }

            _usingA = !_usingA;
            _activeFadeDuration = Mathf.Max(0.05f, crossfadeDuration);
            _fadeProgress = 0f;

            AudioSource incoming = ActiveSource;
            incoming.clip = clip;
            incoming.loop = loop;
            incoming.volume = 0f;
            incoming.Play();
        }

        private void UpdateCrossfade()
        {
            if (_fadeProgress < 1f)
                _fadeProgress = Mathf.MoveTowards(_fadeProgress, 1f, Time.unscaledDeltaTime / _activeFadeDuration);

            float t = Mathf.SmoothStep(0f, 1f, _fadeProgress);
            ActiveSource.volume = ActiveSource.clip != null ? musicVolume * t : 0f;
            OutgoingSource.volume = OutgoingSource.clip != null ? musicVolume * (1f - t) : 0f;

            if (_fadeProgress >= 1f && OutgoingSource.isPlaying)
                OutgoingSource.Stop();
        }

        private void UpdatePlaylistScheduler()
        {
            if (_state != MusicState.Ambient && (_state != MusicState.Custom || _activeCustomPlaylist == null))
                return;

            if (ActiveSource.isPlaying)
                return;

            if (_waitingForGap)
            {
                _nextTrackTimer -= Time.unscaledDeltaTime;
                if (_nextTrackTimer > 0f)
                    return;

                _waitingForGap = false;
                if (_state == MusicState.Ambient)
                {
                    PlayNextFromList(ambientTracks, shuffle: true, loop: false, ref _lastAmbientIndex);
                }
                else if (_activeCustomPlaylist != null)
                {
                    PlayNextFromList(
                        _activeCustomPlaylist.tracks,
                        _activeCustomPlaylist.shuffle,
                        _activeCustomPlaylist.loopTrack,
                        ref _customSeqIndex);
                }
            }
            else
            {
                float minGap = _state == MusicState.Ambient ? ambientGapMin : _activeCustomPlaylist.minGapSeconds;
                float maxGap = _state == MusicState.Ambient ? ambientGapMax : _activeCustomPlaylist.maxGapSeconds;
                _nextTrackTimer = UnityEngine.Random.Range(Mathf.Min(minGap, maxGap), Mathf.Max(minGap, maxGap));
                _waitingForGap = true;
            }
        }

        private void PlayNextFromList(List<AudioClip> list, bool shuffle, bool loop, ref int indexCursor)
        {
            if (list == null || list.Count == 0)
                return;

            var validIndices = new List<int>();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                    validIndices.Add(i);
            }

            if (validIndices.Count == 0)
                return;

            int chosen;
            if (shuffle)
            {
                if (validIndices.Count > 1 && indexCursor >= 0)
                    validIndices.Remove(indexCursor);
                chosen = validIndices[UnityEngine.Random.Range(0, validIndices.Count)];
            }
            else
            {
                int next = (indexCursor + 1) % validIndices.Count;
                chosen = validIndices[next];
            }

            indexCursor = chosen;
            CrossfadeToClip(list[chosen], loop);
        }

        private NamedMusicPlaylist FindPlaylist(string playlistId)
        {
            if (string.IsNullOrWhiteSpace(playlistId))
                return null;

            for (int i = 0; i < customPlaylists.Count; i++)
            {
                if (customPlaylists[i] != null && string.Equals(customPlaylists[i].id, playlistId, StringComparison.OrdinalIgnoreCase))
                    return customPlaylists[i];
            }
            return null;
        }

        private static bool HasAnyValidClip(List<AudioClip> list)
        {
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                    return true;
            }
            return false;
        }
    }
}
