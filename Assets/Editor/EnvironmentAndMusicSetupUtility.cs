using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class EnvironmentAndMusicSetupUtility
    {
        private const string ScenePath = "Assets/Scenes/ChristmasTreePrototype.unity";
        private const string SnowMatPath = "Assets/Materials/Mat_Snow.mat";
        private const string FrozenGroundMatPath = "Assets/Materials/Mat_FrozenGround.mat";

        [MenuItem("Tools/Christmas Tree/Setup Day-Night, Snow & Music")]
        public static void SetupAll()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            GameObject sun = GameObject.Find("/FastSky_Sun");
            if (sun != null && sun.GetComponent<DayNightCycleController>() == null)
                sun.AddComponent<DayNightCycleController>();

            GameObject gameSystems = GameObject.Find("/GameSystems");
            if (gameSystems == null)
                gameSystems = new GameObject("GameSystems");

            if (gameSystems.GetComponent<SnowCoverageManager>() == null)
                gameSystems.AddComponent<SnowCoverageManager>();
            if (gameSystems.GetComponent<MusicManager>() == null)
                gameSystems.AddComponent<MusicManager>();

            Material snowMat = ConfigureSnowMaterial();
            Material frozenGroundMat = ConfigureFrozenGroundMaterial();
            SetupDeformableSnowMesh(snowMat, frozenGroundMat);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[EnvironmentAndMusicSetup] Wired DayNightCycleController, 3D SnowMesh, FrozenGround, SnowCoverageManager, and MusicManager.");
        }

        private static Material ConfigureSnowMaterial()
        {
            Shader snowShader = Shader.Find("Universal Render Pipeline/Custom/SnowLit");
            Material snowMat = AssetDatabase.LoadAssetAtPath<Material>(SnowMatPath);
            if (snowMat == null && snowShader != null)
            {
                snowMat = new Material(snowShader);
                AssetDatabase.CreateAsset(snowMat, SnowMatPath);
            }

            if (snowMat != null && snowShader != null)
            {
                snowMat.shader = snowShader;
                snowMat.SetColor("_BaseColor", new Color(0.34f, 0.31f, 0.29f, 1f));
                snowMat.SetColor("_SnowColor", new Color(0.95f, 0.97f, 1.0f, 1f));
                snowMat.SetColor("_SnowShadowTint", new Color(0.68f, 0.78f, 0.94f, 1f));
                snowMat.SetFloat("_SnowThickness", 0.42f);
                snowMat.SetFloat("_SnowDriftHeight", 0.10f);
                snowMat.SetFloat("_SnowDriftScale", 0.08f);
                snowMat.SetFloat("_SnowBermHeight", 0.14f);
                snowMat.SetFloat("_SnowSinkDepth", 0.05f);
                snowMat.SetFloat("_SnowCoverage", 1f);
                snowMat.SetFloat("_SlopeThreshold", 0.45f);
                snowMat.SetFloat("_SlopeSoftness", 0.25f);
                snowMat.SetFloat("_OcclusionBias", 0.12f);
                snowMat.SetFloat("_OcclusionSoftness", 0.0025f);
                snowMat.SetFloat("_EdgeNoiseStrength", 0.25f);
                snowMat.SetFloat("_EdgeNoiseScale", 0.35f);
                snowMat.SetFloat("_TriplanarScale", 0.15f);
                EditorUtility.SetDirty(snowMat);
            }
            return snowMat;
        }

        private static Material ConfigureFrozenGroundMaterial()
        {
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>(FrozenGroundMatPath);
            Shader triplanar = Shader.Find("Universal Render Pipeline/Custom/TriplanarLit");
            if (triplanar == null)
                triplanar = Shader.Find("Universal Render Pipeline/Lit");

            if (groundMat == null && triplanar != null)
            {
                groundMat = new Material(triplanar);
                AssetDatabase.CreateAsset(groundMat, FrozenGroundMatPath);
            }

            if (groundMat != null && triplanar != null)
            {
                groundMat.shader = triplanar;
                groundMat.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.30f, 1f));
                groundMat.SetFloat("_TopBlend", 0f);
                groundMat.SetFloat("_ClipSnowExclusions", 1f);
                groundMat.SetFloat("_TriplanarScale", 0.22f);
                groundMat.SetFloat("_Smoothness", 0.16f);
                EditorUtility.SetDirty(groundMat);
            }
            return groundMat;
        }

        private static void SetupDeformableSnowMesh(Material snowMat, Material frozenGroundMat)
        {
            Mesh deformableSnow = ProceduralMeshFactory.SaveMeshAsset(
                ProceduralMeshFactory.CreateDeformableSnowMesh(240, 220f),
                "DeformableSnowMesh");

            GameObject snowGround = GameObject.Find("/SnowGround");
            if (snowGround != null && frozenGroundMat != null && snowGround.TryGetComponent<MeshRenderer>(out MeshRenderer groundMr))
                groundMr.sharedMaterial = frozenGroundMat;

            GameObject snowMeshObj = GameObject.Find("/SnowMesh");
            if (snowMeshObj == null)
                snowMeshObj = new GameObject("SnowMesh", typeof(MeshFilter), typeof(MeshRenderer));

            snowMeshObj.transform.position = Vector3.zero;
            snowMeshObj.transform.rotation = Quaternion.identity;
            snowMeshObj.transform.localScale = Vector3.one;

            var mf = snowMeshObj.GetComponent<MeshFilter>() ?? snowMeshObj.AddComponent<MeshFilter>();
            mf.sharedMesh = deformableSnow;

            var mr = snowMeshObj.GetComponent<MeshRenderer>() ?? snowMeshObj.AddComponent<MeshRenderer>();
            if (snowMat != null)
                mr.sharedMaterial = snowMat;
        }
    }
}
