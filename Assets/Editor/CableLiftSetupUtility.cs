using ChristmasTree.Networking;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChristmasTree.Editor
{
    public static class CableLiftSetupUtility
    {
        private const string CableMaterialPath = "Assets/Materials/Mat_LiftCable.mat";
        private const string PanelMaterialPath = "Assets/Materials/Mat_LiftPanel.mat";
        private const string UpButtonMaterialPath = "Assets/Materials/Mat_LiftButtonUp.mat";
        private const string DownButtonMaterialPath = "Assets/Materials/Mat_LiftButtonDown.mat";

        [MenuItem("Tools/Christmas Tree/Setup Cable Lift")]
        public static void SetupCableLift()
        {
            GameObject liftRoot = GameObject.Find("/Lift");
            if (liftRoot == null)
            {
                Debug.LogError("[CableLiftSetup] '/Lift' not found in active scene.");
                return;
            }

            Vector3 liftPos = liftRoot.transform.position;
            float anchorY = 36.5f;
            if (Physics.Raycast(new Vector3(liftPos.x, 5f, liftPos.z), Vector3.up, out RaycastHit upHit, 200f))
                anchorY = upHit.point.y;

            // 1. Materials
            Material cableMat = GetOrCreateLitMaterial(CableMaterialPath, new Color(0.14f, 0.15f, 0.17f, 1f), 0.35f, 0.6f);
            Material panelMat = GetOrCreateLitMaterial(PanelMaterialPath, new Color(0.16f, 0.17f, 0.19f, 1f), 0.3f, 0.5f);
            Material upMat = GetOrCreateLitMaterial(UpButtonMaterialPath, new Color(0.18f, 0.85f, 0.32f, 1f), 0.4f, 0.1f, new Color(0.12f, 0.65f, 0.22f, 1f));
            Material downMat = GetOrCreateLitMaterial(DownButtonMaterialPath, new Color(0.92f, 0.45f, 0.12f, 1f), 0.4f, 0.1f, new Color(0.75f, 0.32f, 0.08f, 1f));

            // 2. Overhead Anchor + Rope Simulation
            GameObject anchorGo = GameObject.Find("/LiftOverheadAnchor");
            if (anchorGo == null)
                anchorGo = new GameObject("LiftOverheadAnchor");
            anchorGo.transform.position = new Vector3(liftPos.x, anchorY, liftPos.z);
            anchorGo.transform.rotation = Quaternion.identity;

            Transform anchorVisual = anchorGo.transform.Find("AnchorBracket");
            if (anchorVisual == null)
            {
                GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.name = "AnchorBracket";
                cyl.transform.SetParent(anchorGo.transform, false);
                cyl.transform.localPosition = new Vector3(0f, -0.15f, 0f);
                cyl.transform.localScale = new Vector3(0.35f, 0.18f, 0.35f);
                if (cyl.TryGetComponent<Collider>(out var col))
                    Object.DestroyImmediate(col);
                if (cyl.TryGetComponent<MeshRenderer>(out var mr))
                    mr.sharedMaterial = panelMat;
            }

            LineRenderer lineRenderer = anchorGo.GetComponent<LineRenderer>();
            if (lineRenderer == null)
                lineRenderer = anchorGo.AddComponent<LineRenderer>();

            LiftRopeSimulation ropeSim = anchorGo.GetComponent<LiftRopeSimulation>();
            if (ropeSim == null)
                ropeSim = anchorGo.AddComponent<LiftRopeSimulation>();

            // 3. Basket Colliders & Rigidbody on /Lift
            Transform liftModel = liftRoot.transform.Find("Lift");
            if (liftModel != null && liftModel.TryGetComponent<MeshCollider>(out var meshCol))
                meshCol.enabled = false;

            Transform barModel = liftRoot.transform.Find("Bar");
            if (barModel != null && barModel.TryGetComponent<BoxCollider>(out var barCol))
                barCol.enabled = false;

            EnsureBoxCollider(liftRoot, "BasketFloorCollider", new Vector3(0f, 0.05f, 0.025f), new Vector3(1.68f, 0.14f, 1.68f));
            EnsureBoxCollider(liftRoot, "BasketWallLeftCollider", new Vector3(-0.82f, 0.65f, 0.025f), new Vector3(0.08f, 1.25f, 1.68f));
            EnsureBoxCollider(liftRoot, "BasketWallRightCollider", new Vector3(0.82f, 0.65f, 0.025f), new Vector3(0.08f, 1.25f, 1.68f));
            EnsureBoxCollider(liftRoot, "BasketWallBackCollider", new Vector3(0f, 0.65f, 0.84f), new Vector3(1.68f, 1.25f, 0.08f));

            Rigidbody rb = liftRoot.GetComponent<Rigidbody>();
            if (rb == null)
                rb = liftRoot.AddComponent<Rigidbody>();
            rb.mass = 260f;
            rb.useGravity = true;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 2.0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints =
                RigidbodyConstraints.FreezeRotationX |
                RigidbodyConstraints.FreezeRotationY |
                RigidbodyConstraints.FreezeRotationZ;

            Transform attachPoint = EnsureChild(liftRoot.transform, "CableAttachPoint", new Vector3(0f, 2.31f, 0.025f));

            CableLiftController controller = liftRoot.GetComponent<CableLiftController>();
            if (controller == null)
                controller = liftRoot.AddComponent<CableLiftController>();

            NetworkObject netObj = liftRoot.GetComponent<NetworkObject>();
            if (netObj == null)
                netObj = liftRoot.AddComponent<NetworkObject>();

            var reserializeMethod = typeof(NetworkObject).GetMethod(
                "ReserializeEditorSetValues",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (reserializeMethod != null)
                reserializeMethod.Invoke(netObj, new object[] { true, true });

            NetworkLiftSync netSync = liftRoot.GetComponent<NetworkLiftSync>();
            if (netSync == null)
                netSync = liftRoot.AddComponent<NetworkLiftSync>();

            // 4. Occupancy Trigger Zone
            Transform occTf = EnsureChild(liftRoot.transform, "OccupancyZone", Vector3.zero);
            BoxCollider occBox = occTf.GetComponent<BoxCollider>();
            if (occBox == null)
                occBox = occTf.gameObject.AddComponent<BoxCollider>();
            occBox.isTrigger = true;
            occBox.center = new Vector3(0f, 1.15f, 0.025f);
            occBox.size = new Vector3(1.48f, 2.10f, 1.48f);

            LiftOccupancyZone occZone = occTf.GetComponent<LiftOccupancyZone>();
            if (occZone == null)
                occZone = occTf.gameObject.AddComponent<LiftOccupancyZone>();
            occZone.Configure(controller);

            // 5. Up / Down Control Box inside Basket
            Transform panelTf = EnsureChild(liftRoot.transform, "ControlPanel", new Vector3(0.68f, 0.95f, 0.28f));
            panelTf.localRotation = Quaternion.Euler(0f, -90f, 0f);

            Transform boxHousing = EnsureChild(panelTf, "Housing", Vector3.zero);
            EnsurePrimitiveVisual(boxHousing.gameObject, PrimitiveType.Cube, new Vector3(0.24f, 0.42f, 0.10f), panelMat, keepCollider: false);

            Transform upBtnTf = EnsureChild(panelTf, "UpButton", new Vector3(0f, 0.09f, 0.06f));
            EnsureControlButton(upBtnTf.gameObject, controller, netSync, +1, "Up", upMat);

            Transform downBtnTf = EnsureChild(panelTf, "DownButton", new Vector3(0f, -0.09f, 0.06f));
            EnsureControlButton(downBtnTf.gameObject, controller, netSync, -1, "Down", downMat);

            // 5b. Stationary Ground Call Station next to the Lift's bottom position
            GameObject groundStation = GameObject.Find("/LiftGroundControlStation");
            if (groundStation == null)
                groundStation = new GameObject("LiftGroundControlStation");
            groundStation.transform.position = new Vector3(liftPos.x + 1.45f, liftPos.y, liftPos.z - 1.35f);
            groundStation.transform.rotation = Quaternion.identity;

            Transform postTf = EnsureChild(groundStation.transform, "Post", new Vector3(0f, 0.55f, 0f));
            EnsurePrimitiveVisual(postTf.gameObject, PrimitiveType.Cube, new Vector3(0.12f, 1.10f, 0.12f), panelMat, keepCollider: true);

            Transform groundHousing = EnsureChild(groundStation.transform, "Housing", new Vector3(0f, 1.15f, 0f));
            EnsurePrimitiveVisual(groundHousing.gameObject, PrimitiveType.Cube, new Vector3(0.24f, 0.42f, 0.12f), panelMat, keepCollider: false);

            Transform groundUpBtn = EnsureChild(groundStation.transform, "UpButton", new Vector3(0f, 1.24f, -0.07f));
            EnsureControlButton(groundUpBtn.gameObject, controller, netSync, +1, "Up", upMat);

            Transform groundDownBtn = EnsureChild(groundStation.transform, "DownButton", new Vector3(0f, 1.06f, -0.07f));
            EnsureControlButton(groundDownBtn.gameObject, controller, netSync, -1, "Down", downMat);

            // 6. Wire Rope & Controller
            float minY = liftPos.y;
            float maxY = Mathf.Max(minY + 4f, anchorY - 4.0f);
            ropeSim.Configure(anchorGo.transform, attachPoint, lineRenderer, 14, 220f, 6.5f, 0.045f, cableMat);
            controller.Configure(rb, anchorGo.transform, attachPoint, ropeSim, minY, maxY);

            EditorUtility.SetDirty(liftRoot);
            EditorUtility.SetDirty(anchorGo);
            EditorUtility.SetDirty(groundStation);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[CableLiftSetup] Setup complete. AnchorY={anchorY:F2}, Travel=[{minY:F2}..{maxY:F2}]");
        }

        private static Transform EnsureChild(Transform parent, string name, Vector3 localPos)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                var go = new GameObject(name);
                child = go.transform;
                child.SetParent(parent, false);
            }
            child.localPosition = localPos;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            return child;
        }

        private static void EnsureBoxCollider(GameObject root, string childName, Vector3 center, Vector3 size)
        {
            Transform tf = EnsureChild(root.transform, childName, Vector3.zero);
            BoxCollider box = tf.GetComponent<BoxCollider>();
            if (box == null)
                box = tf.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = center;
            box.size = size;
        }

        private static void EnsureControlButton(
            GameObject go,
            CableLiftController controller,
            NetworkLiftSync netSync,
            int direction,
            string label,
            Material mat)
        {
            EnsurePrimitiveVisual(go, PrimitiveType.Cube, new Vector3(0.13f, 0.11f, 0.06f), mat, keepCollider: true);
            LiftControlButton btn = go.GetComponent<LiftControlButton>();
            if (btn == null)
                btn = go.AddComponent<LiftControlButton>();
            btn.Configure(controller, netSync, direction, label, go.transform);
        }

        private static void EnsurePrimitiveVisual(GameObject go, PrimitiveType type, Vector3 scale, Material mat, bool keepCollider)
        {
            MeshFilter mf = go.GetComponent<MeshFilter>();
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(type);
                if (mf == null)
                {
                    mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                }
                if (mr == null)
                    mr = go.AddComponent<MeshRenderer>();
                Object.DestroyImmediate(tmp);
            }

            if (keepCollider)
            {
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null)
                    box = go.AddComponent<BoxCollider>();
                box.isTrigger = false;
            }
            else if (go.TryGetComponent<Collider>(out var col))
            {
                Object.DestroyImmediate(col);
            }

            go.transform.localScale = scale;
            mr.sharedMaterial = mat;
        }

        private static Material GetOrCreateLitMaterial(string assetPath, Color baseColor, float smoothness, float metallic, Color? emission = null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
