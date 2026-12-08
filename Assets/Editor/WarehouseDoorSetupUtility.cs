using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChristmasTree;

namespace ChristmasTree.Editor
{
    /// <summary>
    /// Rigs the two textured warehouse gate leaves into a sliding, proximity-driven gate:
    /// builds the slide carriers at the outer jambs, preserves each leaf's world pose, adds
    /// colliders, installs the warm spill light and attaches the cinematic WarehouseDoor
    /// driver. Re-running repairs the same rig instead of duplicating it.
    /// </summary>
    public static class WarehouseDoorSetupUtility
    {
        private const string RootName = "WarehouseDoor";
        private const string CarrierAName = "Slide_A";
        private const string CarrierBName = "Slide_B";
        private const string LegacyCarrierAName = "Hinge_A";
        private const string LegacyCarrierBName = "Hinge_B";
        private const string SpillLightName = "DoorSpill";
        private const string SledName = "ElfBranchSled";

        // Each leaf travels far enough that its inner edge clears the far jamb.
        private const float SlideDistance = 12.2f;

        // The north leaf sweeps through the parked branch sled; keep the sled clear of the arc.
        private const float SledClearX = 59f;

        [MenuItem("Tools/Christmas Tree/Setup Cinematic Warehouse Door")]
        public static void Setup()
        {
            GameObject root = GameObject.Find("/" + RootName);
            if (root == null)
                throw new InvalidOperationException($"[WarehouseDoorSetup] Missing /{RootName} in the active scene.");

            // The gate starts as a model prefab instance, which keeps its child hierarchy
            // locked. Unpack it once so the leaves can be re-parented onto real carriers.
            if (PrefabUtility.IsPartOfPrefabInstance(root))
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            Transform carrierA = FindOrCreateCarrier(root.transform, CarrierAName, LegacyCarrierAName);
            Transform carrierB = FindOrCreateCarrier(root.transform, CarrierBName, LegacyCarrierBName);
            Transform leafA = FindLeaf(root.transform, carrierA, "Door");
            Transform leafB = FindLeaf(root.transform, carrierB, "Door2");

            Bounds leafABounds = WorldBounds(leafA);
            Bounds leafBBounds = WorldBounds(leafB);

            // Track line: the gate plane, with each carrier parked at its leaf's outer jamb.
            float planeX = root.transform.position.x;
            carrierA.position = new Vector3(planeX, 0f, leafABounds.max.z);
            carrierB.position = new Vector3(planeX, 0f, leafBBounds.min.z);
            carrierA.localRotation = Quaternion.identity;
            carrierB.localRotation = Quaternion.identity;

            Reparent(leafA, carrierA);
            Reparent(leafB, carrierB);
            EnsureCollider(leafA);
            EnsureCollider(leafB);

            Light spill = EnsureSpillLight(root.transform, planeX);
            if (spill != null && spill.transform.parent != root.transform)
                spill.transform.SetParent(root.transform, false);

            MoveSledClearOfSwing();

            WarehouseDoor door = root.GetComponent<WarehouseDoor>();
            if (door == null)
                door = root.AddComponent<WarehouseDoor>();
            door.Configure(carrierA, carrierB, new Vector3(planeX + 1.2f, 6.4f, 8f), spill);

            var so = new SerializedObject(door);
            SetObject(so, "leafA", carrierA);
            SetObject(so, "leafB", carrierB);
            SetObject(so, "interiorLight", spill);
            SetVector(so, "doorCentre", new Vector3(planeX + 1.2f, 6.4f, 8f));
            SetFloat(so, "slideDistance", SlideDistance);
            SetFloat(so, "crackDistance", 0.14f);
            SetFloat(so, "unlatchDuration", 0.3f);
            SetFloat(so, "slideDuration", 1.05f);
            SetFloat(so, "overshoot", 0.26f);
            SetFloat(so, "settleDuration", 0.3f);
            SetFloat(so, "closeDuration", 2f);
            SetFloat(so, "openRadius", 11f);
            SetFloat(so, "closeRadius", 17f);
            SetFloat(so, "closeDelay", 4f);
            SetFloat(so, "shakeStrength", 1f);
            SetBool(so, "autoTrigger", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(door);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

            Debug.Log($"[WarehouseDoorSetup] Sliding gate rigged at {root.transform.position}: "
                + $"carriers z={carrierA.position.z:F2}/{carrierB.position.z:F2}, "
                + $"leaves {leafABounds.size.z:F2}/{leafBBounds.size.z:F2} long, "
                + $"travel {SlideDistance:F2} each side, spill light {spill != null}.");
        }

        private static Transform FindOrCreateCarrier(Transform root, string name, string legacyName)
        {
            Transform carrier = root.Find(name);
            if (carrier == null && !string.IsNullOrEmpty(legacyName))
            {
                carrier = root.Find(legacyName);
                if (carrier != null)
                    carrier.name = name;
            }

            if (carrier != null)
                return carrier;

            var go = new GameObject(name);
            carrier = go.transform;
            carrier.SetParent(root, false);
            carrier.localPosition = Vector3.zero;
            carrier.localRotation = Quaternion.identity;
            carrier.localScale = Vector3.one;
            return carrier;
        }

        private static Transform FindLeaf(Transform root, Transform carrier, string leafName)
        {
            Transform leaf = carrier.Find(leafName);
            if (leaf != null)
                return leaf;

            leaf = root.Find(leafName);
            if (leaf == null)
                leaf = root.Find(CarrierAName + "/" + leafName) ?? root.Find(CarrierBName + "/" + leafName);
            if (leaf == null)
                throw new InvalidOperationException($"[WarehouseDoorSetup] Missing leaf '{leafName}' under /{RootName}.");

            return leaf;
        }

        private static void Reparent(Transform leaf, Transform carrier)
        {
            if (leaf.parent == carrier)
                return;

            leaf.SetParent(carrier, true);
        }

        private static void EnsureCollider(Transform leaf)
        {
            MeshFilter filter = leaf.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return;

            BoxCollider box = leaf.GetComponent<BoxCollider>();
            if (box == null)
                box = leaf.gameObject.AddComponent<BoxCollider>();

            Bounds meshBounds = filter.sharedMesh.bounds;
            box.center = meshBounds.center;
            box.size = meshBounds.size;
        }

        private static Light EnsureSpillLight(Transform root, float planeX)
        {
            Transform existing = root.Find(SpillLightName);
            Light light = existing != null ? existing.GetComponent<Light>() : null;
            if (light == null)
            {
                var go = new GameObject(SpillLightName);
                go.transform.SetParent(root, false);
                light = go.AddComponent<Light>();
            }

            light.transform.position = new Vector3(planeX + 2.6f, 8.4f, 8f);
            light.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.86f, 0.68f);
            light.range = 42f;
            light.spotAngle = 95f;
            light.innerSpotAngle = 42f;
            light.intensity = 0f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.82f;
            light.renderMode = LightRenderMode.Auto;
            return light;
        }

        private static void MoveSledClearOfSwing()
        {
            Transform sled = null;
            foreach (Transform candidate in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (candidate.name != SledName)
                    continue;
                sled = candidate;
                break;
            }

            if (sled == null || sled.position.x >= SledClearX)
                return;

            Vector3 position = sled.position;
            sled.position = new Vector3(SledClearX, position.y, position.z);
            EditorUtility.SetDirty(sled);
            Debug.Log($"[WarehouseDoorSetup] Moved {SledName} clear of the door to x={SledClearX}.");
        }

        private static Bounds WorldBounds(Transform transform)
        {
            Renderer[] renderers = transform.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(transform.position, Vector3.zero);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void SetObject(SerializedObject so, string field, UnityEngine.Object value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property != null)
                property.objectReferenceValue = value;
        }

        private static void SetVector(SerializedObject so, string field, Vector3 value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property != null)
                property.vector3Value = value;
        }

        private static void SetFloat(SerializedObject so, string field, float value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property != null)
                property.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string field, bool value)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property != null)
                property.boolValue = value;
        }
    }
}
