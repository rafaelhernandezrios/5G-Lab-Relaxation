#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace MiraiRelaxation.EditorTools
{
    /// <summary>
    /// Creates the runtime materials in Assets/Resources so their shaders are
    /// always included in builds. Materials created purely via Shader.Find()
    /// render pink/magenta in players because Unity strips unreferenced
    /// shaders from builds. Runs automatically on editor load; also available
    /// from the menu (MIRAI → Create Runtime Materials) and callable in
    /// batch mode.
    /// </summary>
    [InitializeOnLoad]
    public static class RuntimeMaterialCreator
    {
        static RuntimeMaterialCreator()
        {
            EditorApplication.delayCall += EnsureMaterials;
        }

        [MenuItem("MIRAI/Create Runtime Materials")]
        public static void EnsureMaterials()
        {
            bool created = false;
            created |= CreateIfMissing("Assets/Resources/VideoUnlit.mat", "Unlit/Texture");
            created |= CreateIfMissing("Assets/Resources/VideoSkybox.mat", "Skybox/Panoramic");
            if (created) AssetDatabase.SaveAssets();
        }

        static bool CreateIfMissing(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return false;

            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[RuntimeMaterialCreator] Shader '{shaderName}' not found.");
                return false;
            }
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            AssetDatabase.CreateAsset(new Material(shader), path);
            Debug.Log($"[RuntimeMaterialCreator] Created {path} ({shaderName}).");
            return true;
        }
    }
}
#endif
