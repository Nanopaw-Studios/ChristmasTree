using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Import rules for the elf. Textures under Assets/Textures/Elf are imported as albedo (sRGB),
    /// normal map (linear, normal-map type), metallic-smoothness and occlusion (linear). The copied
    /// rig FBX is imported as a pure rig source; the unwrapped mesh is a standalone asset built
    /// from it by ElfCharacterBuilder.
    /// </summary>
    public sealed class ElfImportPostprocessor : AssetPostprocessor
    {
        public const string TextureFolder = "Assets/Textures/Elf/";

        private static bool materialsScheduled;

        public override uint GetVersion()
        {
            return 3;
        }

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(TextureFolder, StringComparison.OrdinalIgnoreCase))
                return;

            string file = Path.GetFileNameWithoutExtension(path);
            bool normal = file.EndsWith("_Normal", StringComparison.OrdinalIgnoreCase);
            bool albedo = file.EndsWith("_Albedo", StringComparison.OrdinalIgnoreCase);
            if (!normal && !albedo
                && !file.EndsWith("_MetallicSmoothness", StringComparison.OrdinalIgnoreCase)
                && !file.EndsWith("_Occlusion", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = albedo;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 4;
            importer.textureCompression = albedo || normal
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.streamingMipmaps = false;

            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width > 0 && height > 0)
                importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(width, height)), 32, 2048);
        }

        private void OnPreprocessModel()
        {
            if (!ElfUnwrap.IsElfModel(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            // Generic keeps the skinned mesh import path (Animation Type None imports a static
            // mesh). The prefab supplies the real armature, so this rig source needs no avatar.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            // Keep the skinned-mesh import path; the embedded materials are unused because the
            // prefab is wired to the standalone mesh asset and its Mat_Elf_* materials.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (materialsScheduled)
                return;

            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i].Replace('\\', '/');
                if (path.StartsWith(TextureFolder, StringComparison.OrdinalIgnoreCase)
                    && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    materialsScheduled = true;
                    EditorApplication.delayCall += BuildMaterialsAfterImport;
                    return;
                }
            }
        }

        private static void BuildMaterialsAfterImport()
        {
            materialsScheduled = false;
            try
            {
                ElfCharacterBuilder.EnsureMaterials();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
