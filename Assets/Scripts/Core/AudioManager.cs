using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Фонова музика")]
        public AudioClip battleMusic;
        public AudioClip doubleEnergyMusic;
        [Range(0f, 1f)] public float musicVolume = 0.52f;

        [Header("Звукові ефекти (SFX)")]
        public AudioClip spawnSound;
        public AudioClip towerShotSound;
        public AudioClip swordAttackSound;
        public AudioClip bowAttackSound;
        public AudioClip golemAttackSound;
        public AudioClip droneAttackSound;
        public AudioClip hitSound;
        public AudioClip fireballSound;
        public AudioClip healSound;
        public AudioClip spellSound;
        public AudioClip uiClickSound;
        public AudioClip towerDestroySound;
        public AudioClip victorySound;
        public AudioClip defeatSound;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        private AudioSource musicSource;
        private AudioSource sfxSource;
        private readonly List<AudioSource> pitchPool = new List<AudioSource>();
        private int poolIndex = 0;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.volume = musicVolume;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.volume = sfxVolume;

            // Пул джерел для легкої варіації тону ударів
            for (int i = 0; i < 6; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.volume = sfxVolume;
                pitchPool.Add(src);
            }

            LoadAudioClipsFromResources();
            RegisterInspectorClips();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (battleMusic != null) PlayMusic(battleMusic);
            else PlayMusic("bg_music");
        }

        private void LoadAudioClipsFromResources()
        {
            AudioClip[] loaded = Resources.LoadAll<AudioClip>("Audio");
            foreach (var clip in loaded)
            {
                if (clip != null) clips[clip.name] = clip;
            }

            if (clips.TryGetValue("sword_attack", out var sw)) clips["sword"] = sw;
            if (clips.TryGetValue("bow_attack", out var bw)) clips["bow"] = bw;
            if (clips.TryGetValue("golem_attack", out var gl)) clips["golem"] = gl;
            if (clips.TryGetValue("drone_attack", out var dr)) clips["drone"] = dr;
            if (clips.TryGetValue("fireball_cast", out var fb)) clips["fireball"] = fb;
            if (clips.TryGetValue("heal_cast", out var hl)) clips["heal"] = hl;
            if (clips.TryGetValue("tower_destroy_big", out var td)) clips["tower_destroy"] = td;
        }

        private void RegisterInspectorClips()
        {
            if (battleMusic != null) clips["bg_music"] = battleMusic;
            if (doubleEnergyMusic != null) clips["double_energy_music"] = doubleEnergyMusic;
            if (spawnSound != null) clips["spawn"] = spawnSound;
            if (towerShotSound != null) clips["tower_shot"] = towerShotSound;
            if (swordAttackSound != null) clips["sword"] = swordAttackSound;
            if (bowAttackSound != null) clips["bow"] = bowAttackSound;
            if (golemAttackSound != null) clips["golem"] = golemAttackSound;
            if (droneAttackSound != null) clips["drone"] = droneAttackSound;
            if (hitSound != null) clips["hit"] = hitSound;
            if (fireballSound != null) clips["fireball"] = fireballSound;
            if (healSound != null) clips["heal"] = healSound;
            if (spellSound != null) clips["spell"] = spellSound;
            if (uiClickSound != null) clips["ui_click"] = uiClickSound;
            if (towerDestroySound != null) clips["tower_destroy"] = towerDestroySound;
            if (victorySound != null) clips["victory"] = victorySound;
            if (defeatSound != null) clips["defeat"] = defeatSound;
        }

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null || musicSource == null) return;
            if (musicSource.clip == clip && musicSource.isPlaying) return;

            musicSource.clip = clip;
            musicSource.volume = musicVolume;
            musicSource.loop = true;
            musicSource.Play();
        }

        public void PlayMusic(string trackName)
        {
            if (clips.TryGetValue(trackName, out AudioClip clip))
            {
                PlayMusic(clip);
            }
        }

        public void SwitchToDoubleEnergyMusic()
        {
            if (spellSound != null) PlaySound(spellSound);
            if (doubleEnergyMusic != null) PlayMusic(doubleEnergyMusic);
        }

        public void StopMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Stop();
            }
        }

        public void PlaySound(AudioClip clip, Vector3? position = null, float pitchMin = 1f, float pitchMax = 1f, float volumeScale = 1f)
        {
            if (clip == null) return;

            if (Mathf.Abs(pitchMin - 1f) > 0.001f || Mathf.Abs(pitchMax - 1f) > 0.001f)
            {
                if (pitchPool.Count > 0)
                {
                    AudioSource src = pitchPool[poolIndex];
                    poolIndex = (poolIndex + 1) % pitchPool.Count;
                    src.pitch = Random.Range(pitchMin, pitchMax);
                    src.PlayOneShot(clip, sfxVolume * volumeScale);
                    return;
                }
            }

            if (sfxSource != null)
            {
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
            }
            else if (position.HasValue)
            {
                AudioSource.PlayClipAtPoint(clip, position.Value, sfxVolume * volumeScale);
            }
        }

        public void PlaySound(string soundName, Vector3? position = null)
        {
            if (!clips.TryGetValue(soundName, out AudioClip clip) || clip == null)
            {
                if (soundName == "sword" || soundName == "golem") clips.TryGetValue("hit", out clip);
                else if (soundName == "bow" || soundName == "drone") clips.TryGetValue("tower_shot", out clip);
                else if (soundName == "mage") clips.TryGetValue("fireball", out clip);
                else if (soundName == "fireball" || soundName == "heal") clips.TryGetValue("spell", out clip);
            }

            if (clip == null) return;

            bool isCombatSound = (soundName == "sword" || soundName == "bow" || soundName == "golem" ||
                                  soundName == "drone" || soundName == "mage" || soundName == "tower_shot" || soundName == "hit");

            float pMin = (soundName == "mage") ? 1.28f : (isCombatSound ? 0.92f : 1.0f);
            float pMax = (soundName == "mage") ? 1.42f : (isCombatSound ? 1.08f : 1.0f);
            float vol = (soundName == "mage") ? 0.62f : ((soundName == "fireball" || soundName == "tower_destroy") ? 1.15f : 1.0f);

            PlaySound(clip, position, pMin, pMax, vol);
        }
    }
}
