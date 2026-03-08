using System;
using System.Collections.Generic;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    [Header("Pool")]
    [SerializeField] private int _poolSize = 10;

    [Header("Impact Clips")]
    [SerializeField] private AudioClip _debrisImpactClip;
    [SerializeField] private AudioClip _asteroidImpactClip;
    [SerializeField] private AudioClip _projectileImpactClip;
    [SerializeField] [Range(0f, 1f)] private float _impactVolume = 1f;
    [SerializeField] [Range(0.5f, 1.5f)] private float _impactPitchMin = 0.92f;
    [SerializeField] [Range(0.5f, 1.5f)] private float _impactPitchMax = 1.08f;

    private readonly Queue<AudioSource> _availableSources = new Queue<AudioSource>(10);
    private readonly List<AudioSource> _activeSources = new List<AudioSource>(10);

    private static SoundManager _instance;

    public static SoundManager Instance => _instance;

    public static SoundManager EnsureExists()
    {
        if (_instance != null)
            return _instance;

        _instance = FindFirstObjectByType<SoundManager>();
        if (_instance != null)
            return _instance;

        GameObject managerObject = new GameObject("SoundManager");
        _instance = managerObject.AddComponent<SoundManager>();
        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsurePool();
    }

    private void Update()
    {
        for (int i = _activeSources.Count - 1; i >= 0; i--)
        {
            AudioSource source = _activeSources[i];
            if (source == null)
            {
                _activeSources.RemoveAt(i);
                continue;
            }

            if (source.isPlaying)
                continue;

            ReturnToPool(source, i);
        }
    }

    public void PlayImpact(ImpactSourceType sourceType)
    {
        AudioClip clip = sourceType switch
        {
            ImpactSourceType.Asteroid => _asteroidImpactClip != null ? _asteroidImpactClip : _debrisImpactClip,
            ImpactSourceType.Projectile => _projectileImpactClip != null ? _projectileImpactClip : _debrisImpactClip,
            _ => _debrisImpactClip
        };

        if (clip == null)
            return;

        AudioSource source = RentSource();
        if (source == null)
            return;

        source.clip = clip;
        source.volume = _impactVolume;
        source.pitch = UnityEngine.Random.Range(_impactPitchMin, _impactPitchMax);
        source.time = 0f;
        source.Play();
    }

    private void EnsurePool()
    {
        int targetCount = Mathf.Max(1, _poolSize);
        int existingCount = _availableSources.Count + _activeSources.Count;
        for (int i = existingCount; i < targetCount; i++)
            _availableSources.Enqueue(CreatePooledSource(i));
    }

    private AudioSource RentSource()
    {
        EnsurePool();
        if (_availableSources.Count == 0)
        {
            if (_activeSources.Count == 0)
                return null;

            AudioSource recycled = _activeSources[0];
            ReturnToPool(recycled, 0);
        }

        AudioSource source = _availableSources.Dequeue();
        source.gameObject.SetActive(true);
        _activeSources.Add(source);
        return source;
    }

    private void ReturnToPool(AudioSource source, int activeIndex)
    {
        source.Stop();
        source.clip = null;
        source.gameObject.SetActive(false);
        if (activeIndex >= 0 && activeIndex < _activeSources.Count)
            _activeSources.RemoveAt(activeIndex);
        else
            _activeSources.Remove(source);
        _availableSources.Enqueue(source);
    }

    private AudioSource CreatePooledSource(int index)
    {
        GameObject sourceObject = new GameObject($"PooledAudioSource_{index}");
        sourceObject.transform.SetParent(transform, false);
        sourceObject.SetActive(false);

        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        return source;
    }
}
