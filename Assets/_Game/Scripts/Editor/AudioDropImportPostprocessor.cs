using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Automatically optimizes audio files dropped into Assets/_Game/Resources/AudioDrop/
    /// for WebGL PC + iOS Safari + Mobile performance and low bundle footprint.
    /// </summary>
    public sealed class AudioDropImportPostprocessor : AssetPostprocessor
    {
        private const string AudioDropFolder = "Assets/_Game/Resources/AudioDrop/";

        private void OnPreprocessAudio()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.StartsWith(AudioDropFolder)) return;

            var importer = assetImporter as AudioImporter;
            if (importer == null) return;

            bool isAmbience = norm.IndexOf("/Ambience/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBgm = norm.IndexOf("/BGM/", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isVoice = norm.IndexOf("/Voice/", System.StringComparison.OrdinalIgnoreCase) >= 0;

            // Keep stereo ONLY for Ambience & BGM; all clean studio Voices, SFX & Monsters stay Mono 22050Hz
            // so 68+ voice lines & 60+ SFX clips fit comfortably in ~2-3 MB compressed (WebGL/iOS Safari OOM-safe!).
            importer.forceToMono = !(isAmbience || isBgm);
            importer.loadInBackground = isAmbience || isBgm;
            importer.ambisonic = false;

            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = isBgm ? 0.50f : (isVoice ? 0.44f : (isAmbience ? 0.40f : 0.42f));
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = isBgm ? 44100u : 22050u;
            settings.loadType = (isAmbience || isBgm || isVoice)
                ? AudioClipLoadType.CompressedInMemory
                : AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;

            var webSettings = settings;
            webSettings.compressionFormat = AudioCompressionFormat.AAC;
            // CRITICAL for WebGL/iPhone Safari RAM: keep ALL Voice, Ambience, and BGM CompressedInMemory!
            webSettings.loadType = (isAmbience || isBgm || isVoice)
                ? AudioClipLoadType.CompressedInMemory
                : AudioClipLoadType.DecompressOnLoad;
            importer.SetOverrideSampleSettings("WebGL", webSettings);
        }
    }
}
