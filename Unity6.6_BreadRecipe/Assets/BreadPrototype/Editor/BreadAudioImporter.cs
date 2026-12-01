using UnityEditor;
using UnityEngine;

namespace BreadPrototype.Editor
{
    // Game audio under Resources/Audio: music and ambience loops stream from disk,
    // short effects are decompressed up front so they start without a hitch.
    internal sealed class BreadAudioImporter : AssetPostprocessor
    {
        // Bumping this reimports the audio with the settings below.
        public override uint GetVersion() => 2;

        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Audio/")) return;
            var importer = (AudioImporter)assetImporter;
            bool loop = assetPath.Contains("/Music/") || assetPath.Contains("/Ambience/");
            importer.forceToMono = !loop;
            // The clips are already levelled against each other; normalizing would undo that.
            // (Not exposed by AudioImporter's API; "normalize" is the field in the .meta.)
            var serialized = new SerializedObject(importer);
            SerializedProperty normalize = serialized.FindProperty("normalize");
            if (normalize != null && normalize.boolValue)
            {
                normalize.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.loadInBackground = loop;
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = .7f;
            settings.preloadAudioData = !loop;
            importer.defaultSampleSettings = settings;
        }
    }
}
