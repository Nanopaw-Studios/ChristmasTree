using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Bakes the unwrapped elf mesh asset from the copied rig FBX, builds its ten URP/Lit materials,
    /// and points both elf renderers in NetworkElfPlayer.prefab at them. Textures are copied next to
    /// the rest of the project's art so they can be referenced from the prefab; the originals under
    /// Models/ are untouched.
    /// </summary>
    public static class ElfCharacterBuilder
    {
        public const string TextureFolder = "Assets/Textures/Elf";
        public const string MaterialFolder = "Assets/Materials/Elf";
        public const string MeshFolder = "Assets/Meshes";
        public const string MeshAssetPath = "Assets/Meshes/Elf_Unwrapped.asset";
        public const string SourceTextureFolder = "Models/Elf_Textures";
        public const string PrefabPath = "Assets/Prefabs/NetworkElfPlayer.prefab";

        public static readonly string[] TextureSets =
        {
            "Body", "Belt", "Accent", "Skin", "BeltGold", "Eyes", "Hat", "HatEnd", "Socks", "Shoes"
        };

        private static readonly string[] TextureMaps =
        {
            "Albedo", "Normal", "MetallicSmoothness", "Occlusion"
        };

        [MenuItem("Tools/Christmas Tree/Rebuild Elf Textured Character")]
        public static void RebuildAll()
        {
            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);

            int copied = SyncTextures();
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int set = 0; set < TextureSets.Length; set++)
                for (int map = 0; map < TextureMaps.Length; map++)
                {
                    string path = Path.Combine(TextureFolder, TextureSets[set] + "_" + TextureMaps[map] + ".png");
                    AssetDatabase.ImportAsset(path.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.ImportAsset(ElfUnwrap.ModelAssetPath, ImportAssetOptions.ForceUpdate);
            Mesh mesh = EnsureMeshAsset();
            Material[] materials = EnsureMaterials();
            WirePrefab(materials);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ElfCharacter] Rebuilt elf: {copied} texture(s) copied, {mesh.vertexCount}-vertex mesh, "
                + $"{materials.Length} materials, prefab {PrefabPath} wired to {MeshAssetPath} with the static hat.");
        }

        public static Mesh EnsureMeshAsset()
        {
            GameObject rig = AssetDatabase.LoadAssetAtPath<GameObject>(ElfUnwrap.ModelAssetPath);
            if (rig == null)
                throw new InvalidOperationException($"[ElfCharacter] Missing {ElfUnwrap.ModelAssetPath}.");

            SkinnedMeshRenderer source = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (source == null || source.sharedMesh == null)
                throw new InvalidOperationException($"[ElfCharacter] {ElfUnwrap.ModelAssetPath} has no skinned mesh.");

            Mesh built = ElfUnwrap.BuildMesh(source);
            int expectedVertices = built.vertexCount;
            int expectedBindposes = built.bindposes.Length;

            EnsureFolder(MeshFolder);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, MeshAssetPath);
                existing = built;
            }
            else
            {
                EditorUtility.CopySerialized(built, existing);
                UnityEngine.Object.DestroyImmediate(built);
            }

            if (existing == null || existing.vertexCount != expectedVertices || existing.uv.Length == 0
                || existing.bindposes.Length != expectedBindposes)
            {
                throw new InvalidOperationException($"[ElfCharacter] Failed to write {MeshAssetPath}.");
            }

            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ElfCharacter] Mesh asset ready: {MeshAssetPath} ({existing.vertexCount} verts, "
                + $"{existing.uv.Length} UVs, {existing.bindposes.Length} bind poses).");
            return existing;
        }

        public static Material[] EnsureMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("[ElfCharacter] Universal Render Pipeline/Lit shader is missing.");

            EnsureFolder(MaterialFolder);
            var materials = new List<Material>(TextureSets.Length);
            var missing = new List<string>();
            bool dirty = false;

            for (int i = 0; i < TextureSets.Length; i++)
            {
                string set = TextureSets[i];
                string materialPath = MaterialFolder + "/Mat_Elf_" + set + ".mat";
                Texture2D albedo = LoadMap(set, "Albedo", missing);
                Texture2D normal = LoadMap(set, "Normal", missing);
                Texture2D metallic = LoadMap(set, "MetallicSmoothness", missing);
                Texture2D occlusion = LoadMap(set, "Occlusion", missing);

                if (albedo == null || normal == null || metallic == null || occlusion == null)
                    continue;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(shader) { name = "Mat_Elf_" + set };
                    AssetDatabase.CreateAsset(material, materialPath);
                    dirty = true;
                }
                else if (material.shader != shader)
                {
                    material.shader = shader;
                    dirty = true;
                }

                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_MainTex", albedo);
                material.SetColor("_BaseColor", Color.white);
                material.SetColor("_Color", Color.white);

                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");

                material.SetTexture("_MetallicGlossMap", metallic);
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_GlossMapScale", 1f);
                material.SetFloat("_SmoothnessTextureChannel", 0f);
                material.SetFloat("_WorkflowMode", 1f);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                material.DisableKeyword("_SPECULAR_SETUP");

                // The albedo already carries the bake's ambient occlusion. The separate AO map is
                // there for future relighting, but at full strength it doubles the contact shadows,
                // so dial it back to half.
                material.SetTexture("_OcclusionMap", occlusion);
                material.SetFloat("_OcclusionStrength", 0.5f);
                material.EnableKeyword("_OCCLUSIONMAP");

                material.SetTexture("_EmissionMap", null);
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
                material.SetTexture("_DetailMask", null);
                material.SetTexture("_ParallaxMap", null);
                material.SetTexture("_SpecGlossMap", null);
                material.DisableKeyword("_DETAIL_MULX2");
                material.DisableKeyword("_PARALLAXMAP");

                material.SetFloat("_Surface", 0f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetFloat("_AlphaToMask", 0f);
                material.SetFloat("_Cutoff", 0.5f);
                material.SetFloat("_Cull", 2f);
                material.SetFloat("_ZWrite", 1f);
                material.SetFloat("_SrcBlend", 1f);
                material.SetFloat("_DstBlend", 0f);
                material.SetFloat("_SrcBlendAlpha", 1f);
                material.SetFloat("_DstBlendAlpha", 0f);
                material.SetFloat("_ReceiveShadows", 1f);
                material.SetFloat("_SpecularHighlights", 1f);
                material.SetFloat("_EnvironmentReflections", 1f);
                material.SetFloat("_QueueOffset", 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Opaque");
                material.renderQueue = -1;
                material.enableInstancing = false;

                EditorUtility.SetDirty(material);
                dirty = true;
                materials.Add(material);
            }

            if (dirty)
                AssetDatabase.SaveAssets();

            if (missing.Count > 0)
            {
                Debug.LogWarning("[ElfCharacter] Missing elf textures: " + string.Join(", ", missing)
                    + ". Run Tools/Christmas Tree/Rebuild Elf Textured Character.");
            }

            if (materials.Count != TextureSets.Length)
                throw new InvalidOperationException($"[ElfCharacter] Built {materials.Count} of {TextureSets.Length} elf materials.");

            Debug.Log($"[ElfCharacter] Materials ready: {string.Join(", ", materials.ConvertAll(m => m.name))}.");
            return materials.ToArray();
        }

        public static void WirePrefab(Material[] materials)
        {
            if (materials == null || materials.Length != TextureSets.Length)
                throw new InvalidOperationException("[ElfCharacter] Refusing to wire the prefab without all ten materials.");

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath.Replace('\\', '/').Equals(PrefabPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"[ElfCharacter] Close the prefab stage for {PrefabPath} before rebuilding its references.");

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (mesh == null)
                throw new InvalidOperationException($"[ElfCharacter] Missing {MeshAssetPath}; run the rebuild first.");

            if (mesh.uv.Length != mesh.vertexCount || mesh.uv.Length == 0)
                throw new InvalidOperationException($"[ElfCharacter] {MeshAssetPath} has no UVs; rebuild the mesh asset.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
                throw new InvalidOperationException($"[ElfCharacter] Could not load {PrefabPath}.");

            int wired = 0;
            try
            {
                SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    SkinnedMeshRenderer renderer = renderers[i];
                    if (renderer.bones.Length != mesh.bindposes.Length)
                    {
                        Debug.LogWarning($"[ElfCharacter] Skipping renderer '{renderer.name}' on '{renderer.transform.parent?.name}' "
                            + $"with {renderer.bones.Length} bones; the elf mesh has {mesh.bindposes.Length}.");
                        continue;
                    }

                    renderer.sharedMesh = mesh;
                    renderer.sharedMaterials = materials;
                    wired++;
                }

                if (wired == 0)
                    throw new InvalidOperationException($"[ElfCharacter] No skinned mesh renderers were wired in {PrefabPath}.");

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"[ElfCharacter] Wired {wired} renderer(s) in {PrefabPath} to {MeshAssetPath} and its ten materials.");
        }

        public static int SyncTextures()
        {
            string sourceRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", SourceTextureFolder));
            string targetRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", TextureFolder));
            Directory.CreateDirectory(targetRoot);

            int copied = 0;
            for (int set = 0; set < TextureSets.Length; set++)
            {
                for (int map = 0; map < TextureMaps.Length; map++)
                {
                    string name = TextureSets[set] + "_" + TextureMaps[map] + ".png";
                    string source = Path.Combine(sourceRoot, name);
                    string target = Path.Combine(targetRoot, name);
                    if (!File.Exists(source))
                        throw new FileNotFoundException($"[ElfCharacter] Missing source texture {source}", source);

                    var sourceInfo = new FileInfo(source);
                    if (File.Exists(target))
                    {
                        var targetInfo = new FileInfo(target);
                        if (targetInfo.Length == sourceInfo.Length
                            && targetInfo.LastWriteTimeUtc == sourceInfo.LastWriteTimeUtc)
                        {
                            continue;
                        }
                    }

                    File.Copy(source, target, true);
                    File.SetLastWriteTimeUtc(target, sourceInfo.LastWriteTimeUtc);
                    copied++;
                }
            }

            return copied;
        }

        public static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Texture2D LoadMap(string set, string map, List<string> missing)
        {
            string path = TextureFolder + "/" + set + "_" + map + ".png";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                missing.Add(path);
            return texture;
        }
    }
}
