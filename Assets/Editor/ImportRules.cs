using UnityEditor;
using UnityEngine;

namespace Ironclad.EditorTools
{
    /// <summary>How Ironclad's files come in: the sky as a cubemap, interface art as crisp sprites, the free models as
    /// bare vertex-coloured meshes (the game paints them itself), the music streamed, and Android's notification glyph
    /// readable for the notifications package.</summary>
    public sealed class ImportRules : AssetPostprocessor
    {
        const string Res = "Assets/Resources/";

        void OnPreprocessTexture()
        {
            var tex = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Res + "Sky/"))
            {
                // Poly Haven HDRI (CC0): the skybox, the ambient light and the reflections.
                tex.textureShape = TextureImporterShape.TextureCube;
                tex.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                tex.sRGBTexture = false;
                tex.mipmapEnabled = true;
                tex.maxTextureSize = 1024;
                tex.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath.StartsWith(Res + "UI/"))
            {
                // Plates, rivets and glyphs are drawn at their own size: no mips, no compression blur.
                tex.textureType = TextureImporterType.Sprite;
                tex.spriteImportMode = SpriteImportMode.Single;
                tex.alphaIsTransparency = true;
                tex.mipmapEnabled = false;
                tex.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath == Shipyard.NoticeIcon)
            {
                // Android's status-bar glyph: the notifications package reads its pixels to make each density.
                tex.textureType = TextureImporterType.Default;
                tex.isReadable = true;
                tex.mipmapEnabled = false;
                tex.alphaIsTransparency = true;
                tex.npotScale = TextureImporterNPOTScale.None;
                tex.textureCompression = TextureImporterCompression.Uncompressed;
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Res + "Models/")) return;
            var model = (ModelImporter)assetImporter;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.animationType = ModelImporterAnimationType.None;
            model.importAnimation = false;
            model.importCameras = false;
            model.importLights = false;
            model.importNormals = ModelImporterNormals.Import;
            model.meshCompression = ModelImporterMeshCompression.Medium;
            model.useFileScale = true;
            model.bakeAxisConversion = true;
            model.isReadable = false;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Res + "Audio/Music/")) return;
            var audio = (AudioImporter)assetImporter;
            var music = audio.defaultSampleSettings;
            music.loadType = AudioClipLoadType.Streaming;
            music.compressionFormat = AudioCompressionFormat.Vorbis;
            music.quality = 0.55f;
            audio.defaultSampleSettings = music;
            audio.loadInBackground = true;
        }
    }
}
