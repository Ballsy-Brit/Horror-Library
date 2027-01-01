using System;
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace MyGame.Core
{
    public class SettingsManager : MonoBehaviour
    {
        public static SettingsManager Instance { get; private set; }

        private const string MasterVolumeKey = "master_volume";
        private const string MusicVolumeKey = "music_volume";
        private const string SfxVolumeKey = "sfx_volume";
        private const string LegacyMasterVolumeKey = "settings.masterVolume";
        private const string LegacyMusicVolumeKey = "settings.musicVolume";
        private const string LegacySfxVolumeKey = "settings.sfxVolume";
        private const string AmbientVolumeKey = "settings.ambientVolume";
        private const string MouseSensitivityKey = "settings.mouseSensitivity";
        private const string InvertYKey = "settings.invertY";
        private const string FieldOfViewKey = "settings.fieldOfView";
        private const string FullscreenModeKey = "settings.fullscreenMode";
        private const string ResolutionIndexKey = "settings.resolutionIndex";
        private const string VSyncKey = "settings.vsync";
        private const string FpsLimitKey = "settings.fpsLimit";
        private const string QualityLevelKey = "settings.qualityLevel";
        private const string ShadowQualityKey = "settings.shadowQuality";
        private const string TextureQualityKey = "settings.textureQuality";
        private const string ToggleCrouchKey = "settings.toggleCrouch";

        [Header("Defaults")]
        [SerializeField] private bool dontDestroyOnLoad = true;
        [SerializeField] private float defaultMouseSensitivity = 0.5f;
        [SerializeField] private float defaultFieldOfView = 90f;
        [SerializeField] private bool defaultToggleCrouch = true;
        [SerializeField] private bool defaultUseVSync = false;
        [SerializeField] private int defaultTargetFrameRate = 60;
        [SerializeField] private FullScreenMode defaultFullscreenMode = FullScreenMode.FullScreenWindow;

        [Header("FMOD Bus Paths")]
        [SerializeField] private string masterBusPath = "bus:/";
        [SerializeField] private string musicBusPath = "bus:/Music";
        [SerializeField] private string sfxBusPath = "bus:/SFX";
        [SerializeField] private string ambientBusPath;

        private Resolution[] availableResolutions;

        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 1f;
        public float SfxVolume { get; private set; } = 1f;
        public float AmbientVolume { get; private set; } = 1f;
        public float MouseSensitivity { get; private set; } = 0.5f;
        public bool InvertY { get; private set; }
        public float FieldOfView { get; private set; } = 90f;
        public bool ToggleCrouch { get; private set; } = true;
        public bool UseVSync { get; private set; }
        public int TargetFrameRate { get; private set; } = 60;
        public int QualityLevel { get; private set; }
        public int ShadowQuality { get; private set; }
        public int TextureQuality { get; private set; }
        public int ResolutionIndex { get; private set; }
        public FullScreenMode FullscreenMode { get; private set; } = FullScreenMode.FullScreenWindow;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (dontDestroyOnLoad)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            CaptureAvailableResolutions();
            LoadSettings();
            ApplyAllSettings();
        }

        private void CaptureAvailableResolutions()
        {
            availableResolutions = Screen.resolutions;
            if (availableResolutions == null || availableResolutions.Length == 0)
            {
                availableResolutions = new[] { Screen.currentResolution };
            }
        }

        public IReadOnlyList<Resolution> GetAvailableResolutions()
        {
            return availableResolutions;
        }

        public void LoadSettings()
        {
            MasterVolume = GetSavedAudioVolume(MasterVolumeKey, LegacyMasterVolumeKey, GetDefaultMasterVolume());
            MusicVolume = GetSavedAudioVolume(MusicVolumeKey, LegacyMusicVolumeKey, 1f);
            SfxVolume = GetSavedAudioVolume(SfxVolumeKey, LegacySfxVolumeKey, 1f);
            AmbientVolume = PlayerPrefs.GetFloat(AmbientVolumeKey, 1f);
            MouseSensitivity = PlayerPrefs.GetFloat(MouseSensitivityKey, GetDefaultMouseSensitivity());
            InvertY = PlayerPrefs.GetInt(InvertYKey, 0) == 1;
            FieldOfView = PlayerPrefs.GetFloat(FieldOfViewKey, GetDefaultFieldOfView());
            ToggleCrouch = PlayerPrefs.GetInt(ToggleCrouchKey, GetDefaultToggleCrouch() ? 1 : 0) == 1;
            UseVSync = PlayerPrefs.GetInt(VSyncKey, GetDefaultUseVSync() ? 1 : 0) == 1;
            TargetFrameRate = PlayerPrefs.GetInt(FpsLimitKey, GetDefaultTargetFrameRate());
            QualityLevel = PlayerPrefs.GetInt(QualityLevelKey, QualitySettings.GetQualityLevel());
            ShadowQuality = PlayerPrefs.GetInt(ShadowQualityKey, (int)QualitySettings.shadows);
            TextureQuality = PlayerPrefs.GetInt(TextureQualityKey, QualitySettings.globalTextureMipmapLimit);
            ResolutionIndex = PlayerPrefs.GetInt(ResolutionIndexKey, GetDefaultResolutionIndex());
            FullscreenMode = (FullScreenMode)PlayerPrefs.GetInt(FullscreenModeKey, (int)GetDefaultFullscreenMode());

            ClampValues();
        }

        public void SaveSettings()
        {
            PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
            PlayerPrefs.SetFloat(AmbientVolumeKey, AmbientVolume);
            PlayerPrefs.SetFloat(MouseSensitivityKey, MouseSensitivity);
            PlayerPrefs.SetInt(InvertYKey, InvertY ? 1 : 0);
            PlayerPrefs.SetFloat(FieldOfViewKey, FieldOfView);
            PlayerPrefs.SetInt(ToggleCrouchKey, ToggleCrouch ? 1 : 0);
            PlayerPrefs.SetInt(VSyncKey, UseVSync ? 1 : 0);
            PlayerPrefs.SetInt(FpsLimitKey, TargetFrameRate);
            PlayerPrefs.SetInt(QualityLevelKey, QualityLevel);
            PlayerPrefs.SetInt(ShadowQualityKey, ShadowQuality);
            PlayerPrefs.SetInt(TextureQualityKey, TextureQuality);
            PlayerPrefs.SetInt(ResolutionIndexKey, ResolutionIndex);
            PlayerPrefs.SetInt(FullscreenModeKey, (int)FullscreenMode);
            PlayerPrefs.Save();
        }

        public void ApplyAllSettings()
        {
            ApplyDisplaySettings();
            ApplyQualitySettings();
            ApplyAudioSettings();
        }

        public void ApplyDisplaySettings()
        {
            ClampValues();

            if (availableResolutions != null && availableResolutions.Length > 0)
            {
                int safeIndex = Mathf.Clamp(ResolutionIndex, 0, availableResolutions.Length - 1);
                ResolutionIndex = safeIndex;
                Resolution resolution = availableResolutions[safeIndex];
                Screen.SetResolution(resolution.width, resolution.height, FullscreenMode);
            }

            QualitySettings.vSyncCount = UseVSync ? 1 : 0;
            Application.targetFrameRate = UseVSync ? -1 : TargetFrameRate;

            if (QualityLevel >= 0 && QualityLevel < QualitySettings.names.Length)
            {
                QualitySettings.SetQualityLevel(QualityLevel, true);
            }

            ApplyQualitySettings();
        }

        private void ApplyQualitySettings()
        {
            if (QualityLevel >= 0 && QualityLevel < QualitySettings.names.Length)
            {
                QualitySettings.SetQualityLevel(QualityLevel, true);
            }

            QualitySettings.shadows = (UnityEngine.ShadowQuality)Mathf.Clamp(ShadowQuality, 0, 2);
            QualitySettings.globalTextureMipmapLimit = Mathf.Clamp(TextureQuality, 0, 3);
        }

        public void ApplyAudioSettings()
        {
            ApplyBusVolume(masterBusPath, MasterVolume);
            ApplyBusVolume(string.IsNullOrWhiteSpace(musicBusPath) ? "bus:/Music" : musicBusPath, MusicVolume);
            ApplyBusVolume(string.IsNullOrWhiteSpace(sfxBusPath) ? "bus:/SFX" : sfxBusPath, SfxVolume);
            ApplyBusVolume(ambientBusPath, AmbientVolume);
        }

        private void ApplyBusVolume(string busPath, float volume)
        {
            if (string.IsNullOrWhiteSpace(busPath))
            {
                return;
            }

            if (!RuntimeManager.IsInitialized)
            {
                return;
            }

            if (RuntimeManager.StudioSystem.getBus(busPath, out Bus bus) != FMOD.RESULT.OK)
            {
                Debug.LogWarning($"[SettingsManager] FMOD bus '{busPath}' was not found.");
                return;
            }

            FMOD.RESULT result = bus.setVolume(Mathf.Clamp01(volume));
            if (result != FMOD.RESULT.OK)
            {
                Debug.LogWarning($"[SettingsManager] Failed to set FMOD bus volume for '{busPath}': {result}.");
            }
        }

        private static float GetSavedAudioVolume(string key, string legacyKey, float defaultValue)
        {
            return PlayerPrefs.HasKey(key)
                ? PlayerPrefs.GetFloat(key, defaultValue)
                : PlayerPrefs.GetFloat(legacyKey, defaultValue);
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            ApplyAudioSettings();
            SaveSettings();
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            ApplyAudioSettings();
            SaveSettings();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            ApplyAudioSettings();
            SaveSettings();
        }

        public void SetAmbientVolume(float value)
        {
            AmbientVolume = Mathf.Clamp01(value);
            ApplyAudioSettings();
            SaveSettings();
        }

        public void SetMouseSensitivity(float value)
        {
            MouseSensitivity = Mathf.Clamp(value, 0.05f, 10f);
            SaveSettings();
        }

        public void SetInvertY(bool value)
        {
            InvertY = value;
            SaveSettings();
        }

        public void SetFieldOfView(float value)
        {
            FieldOfView = Mathf.Clamp(value, 60f, 110f);
            SaveSettings();
        }

        public void SetToggleCrouch(bool value)
        {
            ToggleCrouch = value;
            SaveSettings();
        }

        public void SetUseVSync(bool value)
        {
            UseVSync = value;
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetTargetFrameRate(int value)
        {
            TargetFrameRate = Mathf.Clamp(value, -1, 1000);
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetQualityLevel(int value)
        {
            QualityLevel = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetShadowQuality(int value)
        {
            ShadowQuality = Mathf.Clamp(value, 0, 2);
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetTextureQuality(int value)
        {
            TextureQuality = Mathf.Clamp(value, 0, 3);
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetResolutionIndex(int value)
        {
            ResolutionIndex = Mathf.Clamp(value, 0, availableResolutions.Length - 1);
            ApplyDisplaySettings();
            SaveSettings();
        }

        public void SetFullscreenMode(FullScreenMode mode)
        {
            FullscreenMode = mode;
            ApplyDisplaySettings();
            SaveSettings();
        }

        private void ClampValues()
        {
            MasterVolume = Mathf.Clamp01(MasterVolume);
            MusicVolume = Mathf.Clamp01(MusicVolume);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            AmbientVolume = Mathf.Clamp01(AmbientVolume);
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, 0.05f, 10f);
            FieldOfView = Mathf.Clamp(FieldOfView, 60f, 110f);
            TargetFrameRate = Mathf.Clamp(TargetFrameRate, -1, 1000);
            ShadowQuality = Mathf.Clamp(ShadowQuality, 0, 2);
            TextureQuality = Mathf.Clamp(TextureQuality, 0, 3);
            if (availableResolutions != null && availableResolutions.Length > 0)
            {
                ResolutionIndex = Mathf.Clamp(ResolutionIndex, 0, availableResolutions.Length - 1);
            }
        }

        private float GetDefaultMasterVolume() => 1f;
        private float GetDefaultMouseSensitivity() => defaultMouseSensitivity;
        private float GetDefaultFieldOfView() => defaultFieldOfView;
        private bool GetDefaultToggleCrouch() => defaultToggleCrouch;
        private bool GetDefaultUseVSync() => defaultUseVSync;
        private int GetDefaultTargetFrameRate() => defaultTargetFrameRate;
        private int GetDefaultResolutionIndex() => 0;
        private FullScreenMode GetDefaultFullscreenMode() => defaultFullscreenMode;
    }
}
