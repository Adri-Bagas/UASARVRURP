using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CozyValley.Editor
{
    public static class CelShaderMigrator
    {
        private const string CelShaderName = "CozyValley/StylizedCelURP";
        private const string CelTerrainShaderName = "CozyValley/StylizedCelTerrainURP";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";
        private const string UrpTerrainLitShaderName = "Universal Render Pipeline/Terrain/Lit";
        private const string TerrainMatAssetPath = "Assets/Settings/Mat_StylizedCelTerrain.mat";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");

        private static readonly int CelThresholdId = Shader.PropertyToID("_CelThreshold");
        private static readonly int CelSoftnessId = Shader.PropertyToID("_CelSoftness");
        private static readonly int MidtoneThresholdId = Shader.PropertyToID("_MidtoneThreshold");
        private static readonly int MidtoneStrengthId = Shader.PropertyToID("_MidtoneStrength");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int AmbientStrengthId = Shader.PropertyToID("_AmbientStrength");
        private static readonly int SpecularColorId = Shader.PropertyToID("_SpecularColor");
        private static readonly int SpecularThresholdId = Shader.PropertyToID("_SpecularThreshold");
        private static readonly int SpecularSoftnessId = Shader.PropertyToID("_SpecularSoftness");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        private static readonly int RimThresholdId = Shader.PropertyToID("_RimThreshold");

        private static readonly Color DefaultShadowTint = new Color(0.30f, 0.34f, 0.52f, 1f);

        [MenuItem("CozyValley/Rendering/Apply Cel Shader to Scene Materials")]
        public static string ApplyToScene()
        {
            Shader celShader = Shader.Find(CelShaderName);
            Shader celTerrainShader = Shader.Find(CelTerrainShaderName);
            if (celShader == null) return $"ERROR: Shader '{CelShaderName}' not found or failed to compile.";
            if (celTerrainShader == null) return $"ERROR: Shader '{CelTerrainShaderName}' not found or failed to compile.";

            HashSet<Material> uniqueMats = CollectSceneMaterials();
            int converted = 0;
            int skippedTransparent = 0;

            foreach (Material mat in uniqueMats)
            {
                if (IsTransparentMaterial(mat))
                {
                    skippedTransparent++;
                    continue;
                }

                string sName = mat.shader != null ? mat.shader.name : string.Empty;
                if (sName != UrpLitShaderName && sName != CelShaderName)
                    continue;

                SwitchMaterialShaderPreservingBase(mat, celShader);
                ApplyBalancedCelDefaults(mat);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                converted++;
            }

            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMatAssetPath);
            if (terrainMat == null)
            {
                terrainMat = new Material(celTerrainShader) { name = "Mat_StylizedCelTerrain" };
                AssetDatabase.CreateAsset(terrainMat, TerrainMatAssetPath);
            }
            else
            {
                terrainMat.shader = celTerrainShader;
            }

            ApplyTerrainCelDefaults(terrainMat);
            EditorUtility.SetDirty(terrainMat);

            int terrainsUpdated = 0;
            foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(terrain, "Assign Cel Terrain Material");
                terrain.materialTemplate = terrainMat;
                EditorUtility.SetDirty(terrain);
                terrainsUpdated++;
            }

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveOpenScenes();
            }

            return $"Applied Cel Shader: converted={converted}, skippedTransparent={skippedTransparent}, terrains={terrainsUpdated}, SceneDirty={scene.isDirty}";
        }

        [MenuItem("CozyValley/Rendering/Revert Scene Materials to URP Lit")]
        public static string RevertScene()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            Shader urpTerrain = Shader.Find(UrpTerrainLitShaderName);
            if (urpLit == null) return $"ERROR: Shader '{UrpLitShaderName}' not found.";

            HashSet<Material> uniqueMats = CollectSceneMaterials();
            int reverted = 0;
            foreach (Material mat in uniqueMats)
            {
                if (mat.shader == null || mat.shader.name != CelShaderName)
                    continue;

                SwitchMaterialShaderPreservingBase(mat, urpLit);
                EditorUtility.SetDirty(mat);
                reverted++;
            }

            Material defaultTerrainMat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Terrain-Standard.mat");
            int terrainsReverted = 0;
            foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(terrain, "Revert Terrain Material");
                if (defaultTerrainMat != null && urpTerrain != null && defaultTerrainMat.shader == urpTerrain)
                {
                    terrain.materialTemplate = defaultTerrainMat;
                }
                else if (terrain.materialTemplate != null && urpTerrain != null)
                {
                    terrain.materialTemplate.shader = urpTerrain;
                    EditorUtility.SetDirty(terrain.materialTemplate);
                }
                EditorUtility.SetDirty(terrain);
                terrainsReverted++;
            }

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveOpenScenes();
            }

            return $"Reverted to URP Lit: materials={reverted}, terrains={terrainsReverted}, SceneDirty={scene.isDirty}";
        }

        private static HashSet<Material> CollectSceneMaterials()
        {
            var set = new HashSet<Material>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null)
                        set.Add(m);
                }
            }
            return set;
        }

        private static bool IsTransparentMaterial(Material mat)
        {
            if (mat.renderQueue >= 3000)
                return true;
            if (mat.HasProperty(SurfaceId) && mat.GetFloat(SurfaceId) > 0.5f)
                return true;
            return false;
        }

        private static void SwitchMaterialShaderPreservingBase(Material mat, Shader targetShader)
        {
            Texture baseMap = mat.HasProperty(BaseMapId) ? mat.GetTexture(BaseMapId) : null;
            Vector2 scale = mat.HasProperty(BaseMapId) ? mat.GetTextureScale(BaseMapId) : Vector2.one;
            Vector2 offset = mat.HasProperty(BaseMapId) ? mat.GetTextureOffset(BaseMapId) : Vector2.zero;
            Color baseColor = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
            bool hadEmission = mat.IsKeywordEnabled("_EMISSION");
            Color emission = (hadEmission && mat.HasProperty(EmissionColorId)) ? mat.GetColor(EmissionColorId) : Color.black;

            mat.shader = targetShader;

            if (mat.HasProperty(BaseMapId))
            {
                mat.SetTexture(BaseMapId, baseMap);
                mat.SetTextureScale(BaseMapId, scale);
                mat.SetTextureOffset(BaseMapId, offset);
            }
            if (mat.HasProperty(BaseColorId))
                mat.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(EmissionColorId))
                mat.SetColor(EmissionColorId, emission);
        }

        private static void ApplyBalancedCelDefaults(Material mat)
        {
            bool matte = IsMatteMaterialName(mat.name);
            mat.SetFloat(CelThresholdId, 0.22f);
            mat.SetFloat(CelSoftnessId, 0.018f);
            mat.SetFloat(MidtoneThresholdId, -0.10f);
            mat.SetFloat(MidtoneStrengthId, 0.52f);
            mat.SetColor(ShadowColorId, DefaultShadowTint);
            mat.SetFloat(AmbientStrengthId, 0.42f);
            mat.SetColor(SpecularColorId, new Color(1f, 0.98f, 0.92f, matte ? 0.05f : 0.22f));
            mat.SetFloat(SpecularThresholdId, 0.91f);
            mat.SetFloat(SpecularSoftnessId, 0.010f);
            mat.SetColor(RimColorId, new Color(1f, 0.98f, 0.88f, matte ? 0.22f : 0.34f));
            mat.SetFloat(RimPowerId, 3.2f);
            mat.SetFloat(RimThresholdId, 0.52f);
        }

        private static void ApplyTerrainCelDefaults(Material mat)
        {
            mat.SetFloat(CelThresholdId, 0.22f);
            mat.SetFloat(CelSoftnessId, 0.025f);
            mat.SetFloat(MidtoneThresholdId, -0.10f);
            mat.SetFloat(MidtoneStrengthId, 0.52f);
            mat.SetColor(ShadowColorId, DefaultShadowTint);
            mat.SetFloat(AmbientStrengthId, 0.44f);
        }

        private static bool IsMatteMaterialName(string matName)
        {
            string lower = matName.ToLowerInvariant();
            string[] matteKeywords = { "soil", "dirt", "mud", "wood", "bark", "log", "leaf", "leaves", "foliage", "tree", "bush", "grass", "moss", "rock", "stone", "skin", "green", "brown", "hay" };
            foreach (string kw in matteKeywords)
            {
                if (lower.Contains(kw))
                    return true;
            }
            return false;
        }
    }
}
