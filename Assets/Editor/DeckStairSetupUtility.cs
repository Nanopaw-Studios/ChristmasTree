using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Builds the timber stair from the workshop floor up to the south gallery deck,
    /// on the wall that carries the Tree Progress board. The south deck is split around
    /// a stairwell opening so the top of the run lands flush with the deck surface.
    /// The earlier east side cut is restored. Re-running rebuilds instead of duplicating.
    /// </summary>
    public static class DeckStairSetupUtility
    {
        private const string StairRootName = "DeckStair_South";
        private const string SouthDeckName = "Deck_South";
        private const string SouthDeckSnowName = "Deck_South_Snow";
        private const string StructureName = "Workshop_Structure";

        private const float DeckY = 8.75f;
        private const float DeckThickness = 0.5f;
        private const float SnowY = 9.06f;
        private const float SnowThickness = 0.12f;

        private const float StepCount = 30f;
        private const float Rise = 0.3f;
        private const float Run = 0.45f;
        private const float TopX = -1f;
        private const float StairZ = -47.75f;
        private const float StairWidth = 2.4f;

        // Opening in the south deck above the top of the run.
        private const float HoleMinX = -1f;
        private const float HoleMaxX = 4.5f;
        private const float HoleMinZ = -49f;
        private const float HoleMaxZ = -46.5f;

        [MenuItem("Tools/Christmas Tree/Build South Deck Stairs")]
        public static void Build()
        {
            Material timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Workshop/Mat_WorkshopTimber.mat");
            Material dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_VillageDark.mat");
            Material roof = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CabinRoof.mat");
            Material snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SnowCap.mat");

            if (timber == null || dark == null || roof == null || snow == null)
                throw new System.InvalidOperationException("[DeckStair] Missing one of the stair materials.");

            RestoreEastDeck(roof, snow);

            GameObject structure = GameObject.Find(StructureName);
            if (structure == null)
                throw new System.InvalidOperationException($"[DeckStair] Missing /{StructureName} in the active scene.");

            SplitSouthDeck(structure.transform, roof, snow);

            GameObject existing = FindAnywhere(StairRootName);
            if (existing != null)
                Object.DestroyImmediate(existing);

            GameObject root = new GameObject(StairRootName);
            root.transform.SetParent(structure.transform, true);
            Transform r = root.transform;

            BuildSteps(r, timber);
            BuildStairRails(r, dark);
            BuildDeckGuard(r, dark);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

            Debug.Log($"[DeckStair] Built {Mathf.RoundToInt(StepCount)} steps from x {TopX + StepCount * Run:F2} to {TopX:F2}, "
                + $"landing at y {StepCount * Rise:F2}, opening x {HoleMinX:F2}..{HoleMaxX:F2} z {HoleMinZ:F2}..{HoleMaxZ:F2}.");
        }

        private static void RestoreEastDeck(Material roof, Material snow)
        {
            GameObject oldStair = FindAnywhere("DeckStair_East");
            if (oldStair != null)
                Object.DestroyImmediate(oldStair);

            foreach (var n in new[] { "Deck_East_S1", "Deck_East_S2", "Deck_East_S3",
                                      "Deck_East_Snow_S1", "Deck_East_Snow_S2", "Deck_East_Snow_S3" })
            {
                var go = GameObject.Find(n);
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            GameObject east = GameObject.Find("EastGallery_South");
            if (east == null)
                return;

            if (GameObject.Find("Deck_East") == null)
                Slab("Deck_East", new Vector3(31.2f, DeckY, -27f), new Vector3(22.4f, DeckThickness, 48f), roof, east.transform, true);
            if (GameObject.Find("Deck_East_Snow") == null)
                Slab("Deck_East_Snow", new Vector3(31.2f, SnowY, -27f), new Vector3(22.4f, SnowThickness, 48f), snow, east.transform, false);
        }

        private static void SplitSouthDeck(Transform structure, Material roof, Material snow)
        {
            GameObject deck = GameObject.Find(SouthDeckName);
            if (deck != null)
                Object.DestroyImmediate(deck);
            GameObject deckSnow = GameObject.Find(SouthDeckSnowName);
            if (deckSnow != null)
                Object.DestroyImmediate(deckSnow);

            foreach (var n in new[] { "Deck_South_S1", "Deck_South_S2", "Deck_South_S3", "Deck_South_S4",
                                      "Deck_South_Snow_S1", "Deck_South_Snow_S2", "Deck_South_Snow_S3", "Deck_South_Snow_S4" })
            {
                var go = GameObject.Find(n);
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            // West of the opening.
            Slab("Deck_South_S1", new Vector3(-10.5f, DeckY, -36.5f), new Vector3(19f, DeckThickness, 29f), roof, structure, true);
            Slab("Deck_South_Snow_S1", new Vector3(-10.5f, SnowY, -36.5f), new Vector3(19f, SnowThickness, 29f), snow, structure, false);

            // East of the opening.
            Slab("Deck_South_S2", new Vector3(12.25f, DeckY, -36.5f), new Vector3(15.5f, DeckThickness, 29f), roof, structure, true);
            Slab("Deck_South_Snow_S2", new Vector3(12.25f, SnowY, -36.5f), new Vector3(15.5f, SnowThickness, 29f), snow, structure, false);

            // Narrow strip against the south wall.
            Slab("Deck_South_S3", new Vector3(1.75f, DeckY, -50f), new Vector3(5.5f, DeckThickness, 2f), roof, structure, true);
            Slab("Deck_South_Snow_S3", new Vector3(1.75f, SnowY, -50f), new Vector3(5.5f, SnowThickness, 2f), snow, structure, false);

            // North of the opening.
            Slab("Deck_South_S4", new Vector3(1.75f, DeckY, -34.25f), new Vector3(5.5f, DeckThickness, 24.5f), roof, structure, true);
            Slab("Deck_South_Snow_S4", new Vector3(1.75f, SnowY, -34.25f), new Vector3(5.5f, SnowThickness, 24.5f), snow, structure, false);
        }

        private static void BuildSteps(Transform root, Material timber)
        {
            float bottomX = TopX + StepCount * Run;
            for (int i = 0; i < (int)StepCount; i++)
            {
                float top = (i + 1) * Rise;
                float x1 = bottomX - i * Run;
                float x0 = x1 - Run;
                Slab($"DeckStep_{i + 1:00}", new Vector3((x0 + x1) * 0.5f, top * 0.5f, StairZ),
                    new Vector3(Run, top, StairWidth), timber, root, true);
            }
        }

        private static void BuildStairRails(Transform root, Material dark)
        {
            float bottomX = TopX + StepCount * Run;
            float nearZ = StairZ + StairWidth * 0.5f - 0.07f;
            float farZ = StairZ - StairWidth * 0.5f + 0.07f;

            for (int i = 2; i < (int)StepCount; i += 5)
            {
                float top = (i + 1) * Rise;
                float x = bottomX - (i + 0.5f) * Run;
                Slab($"DeckStairRailPost_N{i}", new Vector3(x, top + 0.5f, nearZ), new Vector3(0.08f, 1f, 0.08f), dark, root, true);
                Slab($"DeckStairRailPost_F{i}", new Vector3(x, top + 0.5f, farZ), new Vector3(0.08f, 1f, 0.08f), dark, root, true);
            }

            float topX = TopX + Run * 0.5f;
            float botX = bottomX - Run * 0.5f;
            Bar("DeckStairHandRail_N", new Vector3(botX, Rise + 1.05f, nearZ), new Vector3(topX, StepCount * Rise + 1.05f, nearZ), 0.08f, 0.12f, dark, root);
            Bar("DeckStairMidRail_N", new Vector3(botX, Rise + 0.55f, nearZ), new Vector3(topX, StepCount * Rise + 0.55f, nearZ), 0.07f, 0.08f, dark, root);
            Bar("DeckStairHandRail_F", new Vector3(botX, Rise + 1.05f, farZ), new Vector3(topX, StepCount * Rise + 1.05f, farZ), 0.08f, 0.12f, dark, root);
            Bar("DeckStairMidRail_F", new Vector3(botX, Rise + 0.55f, farZ), new Vector3(topX, StepCount * Rise + 0.55f, farZ), 0.07f, 0.08f, dark, root);
        }

        private static void BuildDeckGuard(Transform root, Material dark)
        {
            // North lip of the opening.
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(HoleMinX + 0.2f, HoleMaxX - 0.2f, i / 2f);
                Slab($"DeckStairGuardPost_N{i}", new Vector3(x, DeckY + 0.5f, HoleMaxZ), new Vector3(0.1f, 1f, 0.1f), dark, root, true);
            }
            Slab("DeckStairGuardTop_N", new Vector3((HoleMinX + HoleMaxX) * 0.5f, DeckY + 1f, HoleMaxZ),
                new Vector3(HoleMaxX - HoleMinX, 0.12f, 0.1f), dark, root, true);
            Slab("DeckStairGuardMid_N", new Vector3((HoleMinX + HoleMaxX) * 0.5f, DeckY + 0.55f, HoleMaxZ),
                new Vector3(HoleMaxX - HoleMinX, 0.08f, 0.08f), dark, root, true);

            // East lip of the opening.
            for (int i = 0; i < 2; i++)
            {
                float z = Mathf.Lerp(HoleMinZ + 0.2f, HoleMaxZ - 0.2f, i);
                Slab($"DeckStairGuardPost_E{i}", new Vector3(HoleMaxX, DeckY + 0.5f, z), new Vector3(0.1f, 1f, 0.1f), dark, root, true);
            }
            Slab("DeckStairGuardTop_E", new Vector3(HoleMaxX, DeckY + 1f, (HoleMinZ + HoleMaxZ) * 0.5f),
                new Vector3(0.1f, 0.12f, HoleMaxZ - HoleMinZ), dark, root, true);
            Slab("DeckStairGuardMid_E", new Vector3(HoleMaxX, DeckY + 0.55f, (HoleMinZ + HoleMaxZ) * 0.5f),
                new Vector3(0.08f, 0.08f, HoleMaxZ - HoleMinZ), dark, root, true);

            // South lip, facing the wall.
            Slab("DeckStairGuardTop_S", new Vector3((HoleMinX + HoleMaxX) * 0.5f, DeckY + 1f, HoleMinZ),
                new Vector3(HoleMaxX - HoleMinX, 0.12f, 0.1f), dark, root, true);
            Slab("DeckStairGuardMid_S", new Vector3((HoleMinX + HoleMaxX) * 0.5f, DeckY + 0.55f, HoleMinZ),
                new Vector3(HoleMaxX - HoleMinX, 0.08f, 0.08f), dark, root, true);
        }

        private static GameObject FindAnywhere(string name)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                if (go.name == name)
                    return go;
            return null;
        }

        private static GameObject Slab(string name, Vector3 centre, Vector3 size, Material mat, Transform parent, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.isStatic = true;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null)
                    Object.DestroyImmediate(col);
            }
            return go;
        }

        private static void Bar(string name, Vector3 a, Vector3 b, float width, float height, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            Vector3 dir = b - a;
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            go.transform.localScale = new Vector3(width, height, dir.magnitude);
            go.isStatic = true;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }
    }
}
