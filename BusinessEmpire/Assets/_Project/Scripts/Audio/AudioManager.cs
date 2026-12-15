using System;
using BusinessEmpire.Alerts;
using BusinessEmpire.Business;
using BusinessEmpire.Core;
using BusinessEmpire.Economy;
using BusinessEmpire.Restaurants;
using BusinessEmpire.Suppliers;
using BusinessEmpire.Upgrades;
using BusinessEmpire.Vehicles;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace BusinessEmpire.Audio
{
    /// <summary>
    /// All game audio in one place, kept cheap for phones:
    /// - a small pool of AudioSources for one-shot effects (2D or 3D)
    /// - background music (one looping source)
    /// - car engine loop (only while you drive), restaurant crowd loop (only while it is busy)
    /// - listens to game events (till scans, payments, alerts, store opening, upgrades, phone)
    /// - every UI button clicks
    /// Volumes come from Phone > Settings and are saved on the device.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class AudioManager : MonoBehaviour
    {
        public const string MusicVolumeKey = "Settings.MusicVolume";
        public const string SfxVolumeKey = "Settings.SfxVolume";
        public const float DefaultMusicVolume = 0.5f;
        public const float DefaultSfxVolume = 1f;

        [Serializable]
        public class SfxEntry
        {
            public Sfx id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0f, 0.3f)] public float pitchJitter = 0.04f;
        }

        [SerializeField] SfxEntry[] effects = Array.Empty<SfxEntry>();
        [SerializeField] AudioClip music;
        [SerializeField] AudioClip engineLoop;
        [SerializeField] AudioClip restaurantLoop;
        [SerializeField] int voices = 12;
        [SerializeField] int npcStepVoices = 4;           // footsteps of other people get their own small pool
        [SerializeField, Range(0f, 1f)] float musicLevel = 0.35f;     // music sits under the effects
        [SerializeField, Range(0f, 1f)] float engineLevel = 0.45f;
        [SerializeField, Range(0f, 1f)] float restaurantLevel = 0.5f;

        public static AudioManager Instance { get; private set; }

        public static float MusicVolume { get; private set; } = DefaultMusicVolume;
        public static float SfxVolume { get; private set; } = DefaultSfxVolume;

        AudioSource[] pool;
        int next;
        AudioSource[] npcPool;
        int nextNpc;
        float[] lastPlayed;
        AudioSource musicSource, engineSource, restaurantSource, truckSource;
        SupplierOrderService supplier;
        Transform listener;
        float npcScanTimer;
        SfxEntry[] byId;
        CarController car;
        RestaurantBusiness restaurant;
        float buttonScanTimer;
        float lastAlertSound = -10f;

        // ---------------- public API ----------------

        /// <summary>Plays a flat (2D) sound: UI, payments you make, alerts.</summary>
        public static void Play(Sfx id, float volume = 1f)
        {
            if (Instance != null) Instance.PlayInternal(id, volume, null);
        }

        /// <summary>Plays a sound in the world - quieter the further the camera is.</summary>
        public static void PlayAt(Sfx id, Vector3 position, float volume = 1f)
        {
            if (Instance != null) Instance.PlayInternal(id, volume, position);
        }

        /// <summary>Footstep of a customer / worker / diner; ignored when far from the camera.</summary>
        public static void NpcStep(Vector3 position, float hearingDistance)
        {
            var m = Instance;
            if (m == null || SfxVolume <= 0.001f) return;
            if (m.listener == null) { var l = FindAnyObjectByType<AudioListener>(); if (l != null) m.listener = l.transform; }
            if (m.listener != null && (m.listener.position - position).sqrMagnitude > hearingDistance * hearingDistance) return;
            var e = m.byId[(int)Sfx.Footstep];
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            var s = m.npcPool[m.nextNpc];
            m.nextNpc = (m.nextNpc + 1) % m.npcPool.Length;
            if (s.isPlaying) return; // pool busy - skip rather than cut a step short
            s.clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
            s.volume = SfxVolume * e.volume * 0.22f;
            s.pitch = 1.05f + UnityEngine.Random.Range(-0.1f, 0.1f);
            s.transform.position = position;
            s.Play();
        }

        public static void SetMusicVolume(float v)
        {
            MusicVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            PlayerPrefs.Save();
            if (Instance != null && Instance.musicSource != null) Instance.musicSource.volume = MusicVolume * Instance.musicLevel;
        }

        public static void SetSfxVolume(float v)
        {
            SfxVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
            PlayerPrefs.Save();
        }

        // ---------------- setup ----------------

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume);
            SfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume);

            byId = new SfxEntry[Enum.GetValues(typeof(Sfx)).Length];
            foreach (var e in effects) if (e != null) byId[(int)e.id] = e;

            pool = new AudioSource[Mathf.Max(4, voices)];
            for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Voice" + i, false);
            npcPool = new AudioSource[Mathf.Max(2, npcStepVoices)];
            for (int i = 0; i < npcPool.Length; i++)
            {
                npcPool[i] = NewSource("NpcStep" + i, false);
                Make3D(npcPool[i], 2f, 14f);
                npcPool[i].priority = 200; // lowest importance
            }
            lastPlayed = new float[byId.Length];
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10f;

            musicSource = NewSource("Music", true);
            musicSource.clip = music;
            musicSource.volume = MusicVolume * musicLevel;
            musicSource.priority = 0;
            if (music != null) musicSource.Play();

            engineSource = NewSource("Engine", true);
            engineSource.clip = engineLoop;
            restaurantSource = NewSource("RestaurantCrowd", true);
            restaurantSource.clip = restaurantLoop;
            Make3D(restaurantSource, 4f, 22f);
            truckSource = NewSource("TruckEngine", true);
            truckSource.clip = engineLoop;
            Make3D(truckSource, 5f, 40f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CarController.DrivingChanged -= OnDrivingChanged;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            return s;
        }

        static void Make3D(AudioSource s, float minDistance, float maxDistance)
        {
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
        }

        void Start()
        {
            foreach (var counter in FindObjectsByType<CheckoutCounter>())
            {
                var c = counter;
                c.ItemScanned += _ => PlayAt(Sfx.TillBeep, c.transform.position, 0.8f);
                c.SaleCompleted += (_, method) => PlayAt(PaymentSound(method), c.transform.position);
            }
            var alerts = FindAnyObjectByType<AlertCenter>();
            if (alerts != null) alerts.Posted += OnAlert;
            var clock = FindAnyObjectByType<GameClock>();
            if (clock != null) clock.StoreOpened += () => Play(Sfx.DoorChime, 0.8f);
            var upgrades = FindAnyObjectByType<UpgradeManager>();
            if (upgrades != null) upgrades.Changed += () => Play(Sfx.Success, 0.8f);
            supplier = FindAnyObjectByType<SupplierOrderService>();
            restaurant = FindAnyObjectByType<RestaurantBusiness>();
            if (restaurant != null)
            {
                var tables = restaurant.Tables;
                Vector3 centre = restaurant.transform.position;
                if (tables.Count > 0)
                {
                    centre = Vector3.zero;
                    foreach (var t in tables) centre += t.transform.position;
                    centre /= tables.Count;
                }
                restaurantSource.transform.position = centre + Vector3.up * 1.5f;
            }
            CarController.DrivingChanged += OnDrivingChanged;
        }

        public static Sfx PaymentSound(PaymentMethod method) => method switch
        {
            PaymentMethod.Card => Sfx.CardPay,
            PaymentMethod.MobileNfc => Sfx.NfcPay,
            _ => Sfx.CashRegister
        };

        void OnAlert(Alert alert)
        {
            if (alert == null) return;
            // Same calm rule as the pop-ups: only important alerts make a sound, and not too often.
            Sfx? sound = alert.Kind switch
            {
                AlertKind.TruckArrived => Sfx.TruckHorn,
                AlertKind.ThiefCaught => Sfx.Whistle,
                AlertKind.Theft or AlertKind.Suspicious => Sfx.AlertUrgent,
                _ => (Sfx?)null
            };
            if (sound == null || Time.unscaledTime - lastAlertSound < 2f) return;
            lastAlertSound = Time.unscaledTime;
            Play(sound.Value, sound == Sfx.Whistle ? 0.6f : 0.8f);
        }

        void OnDrivingChanged(CarController driven)
        {
            if (driven != null || car != null) PlayAt(Sfx.CarDoor, (driven != null ? driven : car).transform.position);
            car = driven;
            if (car != null && engineLoop != null)
            {
                engineSource.pitch = 0.8f;
                engineSource.volume = 0f;
                engineSource.Play();
            }
            else engineSource.Stop();
        }

        // ---------------- per frame ----------------

        void Update()
        {
            if (car != null)
            {
                float speed01 = Mathf.Clamp01(car.SpeedKmh / 55f);
                float gas = car.PedalGas;
                engineSource.pitch = Mathf.Lerp(engineSource.pitch, 0.75f + speed01 * 1.1f + gas * 0.12f, Time.deltaTime * 6f);
                engineSource.volume = SfxVolume * engineLevel * (0.55f + 0.3f * speed01 + 0.15f * gas);
            }

            if (restaurant != null && restaurantLoop != null)
            {
                bool busy = restaurant.IsOpen && restaurant.Tables.Count > 0 && AnyTableTaken();
                float target = busy ? SfxVolume * restaurantLevel : 0f;
                restaurantSource.volume = Mathf.MoveTowards(restaurantSource.volume, target, Time.deltaTime * 0.3f);
                if (restaurantSource.volume > 0f && !restaurantSource.isPlaying) restaurantSource.Play();
                else if (restaurantSource.volume <= 0f && restaurantSource.isPlaying) restaurantSource.Pause();
            }

            // Delivery truck engine while it drives in or out
            var truck = supplier != null ? supplier.ActiveTruck : null;
            bool truckMoving = truck != null && truck.isActiveAndEnabled && !truck.IsParked && engineLoop != null;
            if (truckMoving)
            {
                truckSource.transform.position = truck.transform.position;
                truckSource.pitch = 0.6f;
                truckSource.volume = SfxVolume * engineLevel * 0.9f;
                if (!truckSource.isPlaying) truckSource.Play();
            }
            else if (truckSource.isPlaying) truckSource.Stop();

            // Footsteps for every person walking around (customers, staff, diners)
            npcScanTimer -= Time.unscaledDeltaTime;
            if (npcScanTimer <= 0f)
            {
                npcScanTimer = 1f;
                foreach (var agent in FindObjectsByType<NavMeshAgent>())
                    if (!agent.TryGetComponent<NpcFootsteps>(out _)) agent.gameObject.AddComponent<NpcFootsteps>();
            }

            // Give new UI buttons a click (phone screens are rebuilt often, so look a few times a second).
            buttonScanTimer -= Time.unscaledDeltaTime;
            if (buttonScanTimer <= 0f)
            {
                buttonScanTimer = 0.2f;
                foreach (var b in FindObjectsByType<Button>())
                    if (!b.TryGetComponent<ButtonClickSound>(out _)) b.gameObject.AddComponent<ButtonClickSound>();
            }
        }

        bool AnyTableTaken()
        {
            foreach (var t in restaurant.Tables) if (t != null && t.State == TableState.Occupied) return true;
            return false;
        }

        // ---------------- internals ----------------

        void PlayInternal(Sfx id, float volume, Vector3? position)
        {
            if (SfxVolume <= 0.001f) return;
            var e = byId[(int)id];
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            // the same sound many times in the same instant (e.g. Fast stock) plays once
            if (Time.unscaledTime - lastPlayed[(int)id] < 0.06f) return;
            lastPlayed[(int)id] = Time.unscaledTime;
            var clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
            if (clip == null) return;

            var s = pool[next];
            next = (next + 1) % pool.Length;
            s.Stop();
            s.clip = clip;
            s.volume = SfxVolume * e.volume * volume;
            s.pitch = 1f + UnityEngine.Random.Range(-e.pitchJitter, e.pitchJitter);
            if (position.HasValue)
            {
                Make3D(s, 3f, 30f);
                s.transform.position = position.Value;
            }
            else s.spatialBlend = 0f;
            s.Play();
        }
    }
}
