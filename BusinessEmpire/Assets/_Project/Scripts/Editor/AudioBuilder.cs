using System.Collections.Generic;
using BusinessEmpire.Audio;
using BusinessEmpire.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BusinessEmpire.EditorTools
{
    /// <summary>
    /// Tools > Greybox > Setup Sound and Music (also part of Build M2).
    /// - Phone-friendly import settings for Assets/_Project/Audio (mono, small, compressed music)
    /// - AudioManager on GameSystems with every clip assigned, FootstepAudio on the player
    /// The WAVs are made by AudioSource/generate_audio.py (synthesised, no third-party audio).
    /// Safe to run again.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class AudioBuilder
    {
        const string Root = "Assets/_Project/Audio";

        [MenuItem("Tools/Greybox/Setup Sound and Music")]
        public static void SetupFromMenu()
        {
            SetupInActiveScene();
            EditorSceneManager.SaveOpenScenes();
        }

        public static void SetupInActiveScene()
        {
            ApplyImportSettings();

            var systems = GameObject.Find("GameSystems") ?? new GameObject("GameSystems");
            var manager = systems.GetComponent<AudioManager>() ?? systems.AddComponent<AudioManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("music").objectReferenceValue = Clip("Music/MUS_ShopLoop");
            so.FindProperty("engineLoop").objectReferenceValue = Clip("Ambience/AMB_CarEngineLoop");
            so.FindProperty("restaurantLoop").objectReferenceValue = Clip("Ambience/AMB_RestaurantLoop");

            var entries = new List<(Sfx id, string[] clips, float volume, float jitter)>
            {
                (Sfx.TillBeep, new[] { "SFX_TillBeep" }, 0.5f, 0.02f),
                (Sfx.CashRegister, new[] { "SFX_CashRegister" }, 0.7f, 0.03f),
                (Sfx.CardPay, new[] { "SFX_CardPay" }, 0.55f, 0f),
                (Sfx.NfcPay, new[] { "SFX_NfcPay" }, 0.55f, 0f),
                (Sfx.Coin, new[] { "SFX_Coin" }, 0.6f, 0.05f),
                (Sfx.TruckHorn, new[] { "SFX_TruckHorn" }, 0.55f, 0f),
                (Sfx.DoorChime, new[] { "SFX_DoorChime" }, 0.6f, 0f),
                (Sfx.CarDoor, new[] { "SFX_CarDoor" }, 0.8f, 0.05f),
                (Sfx.Whistle, new[] { "SFX_Whistle" }, 0.45f, 0f),
                (Sfx.UiClick, new[] { "SFX_UiClick" }, 0.6f, 0.05f),
                (Sfx.PhoneOpen, new[] { "SFX_PhoneOpen" }, 0.5f, 0f),
                (Sfx.PhoneClose, new[] { "SFX_PhoneClose" }, 0.5f, 0f),
                (Sfx.AlertPing, new[] { "SFX_AlertPing" }, 0.6f, 0f),
                (Sfx.AlertUrgent, new[] { "SFX_AlertUrgent" }, 0.55f, 0f),
                (Sfx.Success, new[] { "SFX_Success" }, 0.6f, 0f),
                (Sfx.Footstep, new[] { "SFX_Footstep1", "SFX_Footstep2", "SFX_Footstep3", "SFX_Footstep4" }, 0.5f, 0.08f),
                (Sfx.BoxPickup, new[] { "SFX_BoxPickup" }, 0.6f, 0.08f),
                (Sfx.BoxDrop, new[] { "SFX_BoxDrop" }, 0.6f, 0.08f),
                (Sfx.ShelfStock, new[] { "SFX_ShelfStock" }, 0.6f, 0.06f),
                (Sfx.ItemPick, new[] { "SFX_ItemPick1", "SFX_ItemPick2", "SFX_ItemPick3" }, 0.6f, 0.1f),
                (Sfx.Sizzle, new[] { "SFX_Sizzle" }, 0.45f, 0.05f),
                (Sfx.PlateClink, new[] { "SFX_PlateClink" }, 0.55f, 0.06f),
                (Sfx.Mop, new[] { "SFX_Mop" }, 0.6f, 0.08f),
                (Sfx.Talk, new[] { "SFX_Talk1", "SFX_Talk2", "SFX_Talk3", "SFX_Talk4" }, 0.45f, 0.18f),
            };
            var list = so.FindProperty("effects");
            list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").enumValueIndex = (int)entries[i].id;
                e.FindPropertyRelative("volume").floatValue = entries[i].volume;
                e.FindPropertyRelative("pitchJitter").floatValue = entries[i].jitter;
                var clips = e.FindPropertyRelative("clips");
                clips.arraySize = entries[i].clips.Length;
                for (int c = 0; c < entries[i].clips.Length; c++)
                    clips.GetArrayElementAtIndex(c).objectReferenceValue = Clip("SFX/" + entries[i].clips[c]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var motor = Object.FindAnyObjectByType<PlayerMotor>(FindObjectsInactive.Include);
            if (motor != null && motor.GetComponent<FootstepAudio>() == null) motor.gameObject.AddComponent<FootstepAudio>();

            EditorSceneManager.MarkSceneDirty(systems.scene);
            Debug.Log("[Audio] Sound and music set up.");
        }

        static AudioClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/{path}.wav");
            if (clip == null) Debug.LogWarning($"[Audio] Missing {Root}/{path}.wav - run AudioSource/generate_audio.py");
            return clip;
        }

        static void ApplyImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;
                bool music = path.Contains("/Music/");
                bool loop = music || path.Contains("/Ambience/");
                importer.forceToMono = true;
                importer.loadInBackground = music;
                var s = importer.defaultSampleSettings;
                s.preloadAudioData = !music;
                if (music)
                {
                    s.loadType = AudioClipLoadType.Streaming;             // never fully in memory
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.5f;
                }
                else if (loop)
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.6f;
                }
                else
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;      // short effects: no CPU to decode while playing
                    s.compressionFormat = AudioCompressionFormat.ADPCM;
                }
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
            }
        }
    }
}
