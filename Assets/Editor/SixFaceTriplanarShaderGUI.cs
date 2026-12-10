using UnityEditor;
using UnityEngine;

namespace ChristmasTree.Editor
{
    public class SixFaceTriplanarShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            EditorGUILayout.LabelField("General Settings", EditorStyles.boldLabel);
            DrawProp(materialEditor, properties, "_TriplanarSharpness");
            DrawProp(materialEditor, properties, "_ObjectSpace");
            DrawProp(materialEditor, properties, "_ClipSnowExclusions");

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Parallax Occlusion Mapping", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProp(materialEditor, properties, "_ParallaxSteps");
                DrawProp(materialEditor, properties, "_ParallaxAO");
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Default Surface (All Unassigned Faces)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProp(materialEditor, properties, "_BaseMap");
                DrawProp(materialEditor, properties, "_BaseColor");
                DrawProp(materialEditor, properties, "_BumpMap");
                DrawProp(materialEditor, properties, "_BumpScale");
                DrawProp(materialEditor, properties, "_HeightMap");
                DrawProp(materialEditor, properties, "_ParallaxHeight");
                DrawProp(materialEditor, properties, "_EmissionMap");
                DrawProp(materialEditor, properties, "_EmissionColor");
                DrawProp(materialEditor, properties, "_BaseScale");
                DrawProp(materialEditor, properties, "_BaseSmoothness");
                DrawProp(materialEditor, properties, "_BaseMetallic");
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Per-Face Overrides", EditorStyles.boldLabel);
            DrawFaceSection(materialEditor, properties, "Top (+Y / Floor)", "_UseTopFace", "_TopMap", "_TopColor", "_TopBumpMap", "_TopBumpScale", "_TopEmissionMap", "_TopEmissionColor", "_TopScale", "_TopSmoothness", "_TopMetallic", "_TopHeightMap", "_TopParallaxHeight");
            DrawFaceSection(materialEditor, properties, "Bottom (-Y / Ceiling)", "_UseBottomFace", "_BottomMap", "_BottomColor", "_BottomBumpMap", "_BottomBumpScale", "_BottomEmissionMap", "_BottomEmissionColor", "_BottomScale", "_BottomSmoothness", "_BottomMetallic");
            DrawFaceSection(materialEditor, properties, "Right (+X)", "_UsePosXFace", "_PosXMap", "_PosXColor", "_PosXBumpMap", "_PosXBumpScale", "_PosXEmissionMap", "_PosXEmissionColor", "_PosXScale", "_PosXSmoothness", "_PosXMetallic");
            DrawFaceSection(materialEditor, properties, "Left (-X)", "_UseNegXFace", "_NegXMap", "_NegXColor", "_NegXBumpMap", "_NegXBumpScale", "_NegXEmissionMap", "_NegXEmissionColor", "_NegXScale", "_NegXSmoothness", "_NegXMetallic");
            DrawFaceSection(materialEditor, properties, "Front (+Z)", "_UsePosZFace", "_PosZMap", "_PosZColor", "_PosZBumpMap", "_PosZBumpScale", "_PosZEmissionMap", "_PosZEmissionColor", "_PosZScale", "_PosZSmoothness", "_PosZMetallic");
            DrawFaceSection(materialEditor, properties, "Back (-Z)", "_UseNegZFace", "_NegZMap", "_NegZColor", "_NegZBumpMap", "_NegZBumpScale", "_NegZEmissionMap", "_NegZEmissionColor", "_NegZScale", "_NegZSmoothness", "_NegZMetallic");
        }

        private static void DrawFaceSection(
            MaterialEditor editor,
            MaterialProperty[] props,
            string title,
            string toggleName,
            string mapName,
            string colorName,
            string bumpName,
            string bumpScaleName,
            string emitMapName,
            string emitColorName,
            string scaleName,
            string smoothName,
            string metalName,
            string heightMapName = null,
            string parallaxHeightName = null)
        {
            MaterialProperty toggle = FindProperty(toggleName, props, false);
            if (toggle == null)
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                editor.ShaderProperty(toggle, title);
                if (toggle.floatValue > 0.5f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(editor, props, mapName);
                    DrawProp(editor, props, colorName);
                    DrawProp(editor, props, bumpName);
                    DrawProp(editor, props, bumpScaleName);
                    if (heightMapName != null) DrawProp(editor, props, heightMapName);
                    if (parallaxHeightName != null) DrawProp(editor, props, parallaxHeightName);
                    DrawProp(editor, props, emitMapName);
                    DrawProp(editor, props, emitColorName);
                    DrawProp(editor, props, scaleName);
                    DrawProp(editor, props, smoothName);
                    DrawProp(editor, props, metalName);
                    EditorGUI.indentLevel--;
                }
            }
        }

        private static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name)
        {
            MaterialProperty p = FindProperty(name, props, false);
            if (p != null)
                editor.ShaderProperty(p, p.displayName);
        }
    }
}
