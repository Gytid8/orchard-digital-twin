using UnityEditor;
using UnityEngine;

namespace Zigui.Orchard.Editor
{
    public static class ZiguiMaterials
    {
        [MenuItem("Tools/Zigui Orchard/Use URP materials")]
        static void UseURP() => ConvertMaterials(true);

        [MenuItem("Tools/Zigui Orchard/Use Built-in materials")]
        static void UseStandard() => ConvertMaterials(false);

        static void ConvertMaterials(bool urp)
        {
            var lit = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            var unlit = Shader.Find(urp ? "Universal Render Pipeline/Unlit" : "Unlit/Texture");
            if (!lit || !unlit)
            {
                Debug.LogError("Zigui Orchard: target shaders unavailable. Check project render pipeline.");
                return;
            }

            int changed = 0;
            foreach (var id in AssetDatabase.FindAssets("t:Material", new[]{"Assets/ZiguiOrchard/Materials"}))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
                if (!m) continue;
                var tex = m.mainTexture;
                bool sky = tex && tex.name == "Valley";
                var target = sky ? unlit : lit;
                if (m.shader == target) continue;
                var color = sky ? Color.white : m.color;
                var gloss = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") :
                    (m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.18f);
                Undo.RecordObject(m, "Change orchard shader");
                m.shader = target;
                m.SetTexture(urp ? "_BaseMap" : "_MainTex", tex);
                if (!sky || urp) m.SetColor(urp ? "_BaseColor" : "_Color", color);
                if (!sky) m.SetFloat(urp ? "_Smoothness" : "_Glossiness", gloss);
                if (urp) m.SetFloat("_Cull", 0);
                EditorUtility.SetDirty(m);
                changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Zigui Orchard: changed " + changed + " materials.");
        }
    }
}
