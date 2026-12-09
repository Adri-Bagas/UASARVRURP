using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CozyValley.World
{
    [ExecuteAlways]
    public class StylizedGrassRenderer : MonoBehaviour
    {
        [Header("Terrain & Assets")]
        [SerializeField] private Terrain targetTerrain;
        [SerializeField] private ComputeShader placementCompute;
        [SerializeField] private Material grassMaterial;
        [SerializeField] private Texture2D terrainColorMapOverride;

        [Header("Low-Poly 3D Blade Mesh")]
        [SerializeField, Range(2, 3)] private int bladeSegments = 2; // 2 = 3 tris/blade, 3 = 5 tris/blade
        [SerializeField, Range(1, 5)] private int bladesPerClump = 5;
        [SerializeField] private Vector2 widthRange = new Vector2(0.025f, 0.042f);
        [SerializeField] private Vector2 heightRange = new Vector2(0.16f, 0.92f);

        [Header("Density, Simplex Noise & LOD Culling")]
        [SerializeField, Range(0.12f, 1.25f)] private float cellSpacing = 0.20f;
        [SerializeField, Range(15f, 90f)] private float thinStartDistance = 38f;
        [SerializeField, Range(0.05f, 0.50f)] private float farDensityMin = 0.14f;
        [SerializeField, Range(30f, 180f)] private float maxDrawDistance = 110f;
        [SerializeField, Range(0.01f, 0.20f)] private float clumpNoiseScale = 0.045f;
        [SerializeField, Range(0.00f, 0.65f)] private float clumpThreshold = 0.06f;
        [SerializeField, Range(0.01f, 0.20f)] private float heightNoiseScale = 0.032f;

        [Header("Terrain Placement Mask")]
        [SerializeField, Range(0.10f, 0.95f)] private float minGrassWeight = 0.55f;
        [SerializeField, Range(0.05f, 0.90f)] private float maxNonGrassWeight = 0.40f;
        [SerializeField, Range(0.40f, 0.98f)] private float minSlopeNormalY = 0.72f;
        [SerializeField] private float waterLevelY = 6.2f;
        [SerializeField, Range(0.5f, 8.0f)] private float occlusionMargin = 2.0f;
        [SerializeField] private float heightmapUnpackScale = 2.0f;

        [Header("Wind & Player Interaction")]
        [SerializeField] private bool animateInEditMode = false;
        [SerializeField] private Transform playerTransform;
        [SerializeField, Range(0.0f, 4.0f)] private float playerBendRadius = 1.6f;

        private static readonly HashSet<StylizedGrassRenderer> ActiveRenderers = new HashSet<StylizedGrassRenderer>();

        public static void DrawGrassMask(CommandBuffer cmd)
        {
            foreach (StylizedGrassRenderer r in ActiveRenderers)
            {
                if (r != null && r.isActiveAndEnabled && r._bladeMesh != null && r.grassMaterial != null && r._argsBuffer != null && r._mpb != null)
                    cmd.DrawMeshInstancedIndirect(r._bladeMesh, 0, r.grassMaterial, 2, r._argsBuffer, 0, r._mpb);
            }
        }

        private const int InstanceStrideBytes = 36; // float3 pos + float rot + float2 scale + float hash + float age + float lodFade

        private ComputeBuffer _visibleBuffer;
        private ComputeBuffer _argsBuffer;

        private Mesh _bladeMesh;
        private int _builtSegments;
        private int _builtBlades;
        private Texture2D _bakedTerrainColorMap;
        private MaterialPropertyBlock _mpb;

        private int _kernelId = -1;
        private int _allocatedGridDim;
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private readonly Vector4[] _frustumPlaneVectors = new Vector4[6];

        private static readonly int TerrainHeightMapId = Shader.PropertyToID("_TerrainHeightMap");
        private static readonly int TerrainSplatMap0Id = Shader.PropertyToID("_TerrainSplatMap0");
        private static readonly int TerrainSplatMap1Id = Shader.PropertyToID("_TerrainSplatMap1");
        private static readonly int VisibleGrassBufferId = Shader.PropertyToID("_VisibleGrassBuffer");
        private static readonly int FrustumPlanesId = Shader.PropertyToID("_FrustumPlanes");
        private static readonly int GrassFrustumPlanesId = Shader.PropertyToID("_GrassFrustumPlanes");
        private static readonly int TerrainPosId = Shader.PropertyToID("_TerrainPos");
        private static readonly int TerrainSizeId = Shader.PropertyToID("_TerrainSize");
        private static readonly int InvTerrainSizeId = Shader.PropertyToID("_InvTerrainSize");
        private static readonly int CameraPosId = Shader.PropertyToID("_CameraPos");
        private static readonly int GridOriginXZId = Shader.PropertyToID("_GridOriginXZ");
        private static readonly int GridDimId = Shader.PropertyToID("_GridDim");
        private static readonly int CellSpacingId = Shader.PropertyToID("_CellSpacing");
        private static readonly int ThinStartDistanceId = Shader.PropertyToID("_ThinStartDistance");
        private static readonly int FarDensityMinId = Shader.PropertyToID("_FarDensityMin");
        private static readonly int MaxDrawDistanceId = Shader.PropertyToID("_MaxDrawDistance");
        private static readonly int MinGrassWeightId = Shader.PropertyToID("_MinGrassWeight");
        private static readonly int MaxNonGrassWeightId = Shader.PropertyToID("_MaxNonGrassWeight");
        private static readonly int MinSlopeNormalYId = Shader.PropertyToID("_MinSlopeNormalY");
        private static readonly int WaterLevelYId = Shader.PropertyToID("_WaterLevelY");
        private static readonly int OcclusionMarginId = Shader.PropertyToID("_OcclusionMargin");
        private static readonly int HeightmapUnpackScaleId = Shader.PropertyToID("_HeightmapUnpackScale");
        private static readonly int HeightmapIsRGPackedId = Shader.PropertyToID("_HeightmapIsRGPacked");
        private static readonly int HeightmapResId = Shader.PropertyToID("_HeightmapRes");
        private static readonly int ClumpNoiseScaleId = Shader.PropertyToID("_ClumpNoiseScale");
        private static readonly int ClumpThresholdId = Shader.PropertyToID("_ClumpThreshold");
        private static readonly int HeightNoiseScaleId = Shader.PropertyToID("_HeightNoiseScale");
        private static readonly int WidthRangeId = Shader.PropertyToID("_WidthRange");
        private static readonly int HeightRangeId = Shader.PropertyToID("_HeightRange");
        private static readonly int TerrainColorMapId = Shader.PropertyToID("_TerrainColorMap");
        private static readonly int GrassTimeId = Shader.PropertyToID("_GrassTime");
        private static readonly int GrassInteractorPosId = Shader.PropertyToID("_GrassInteractorPos");

        private void OnEnable()
        {
            ActiveRenderers.Add(this);
            if (targetTerrain == null)
                targetTerrain = Terrain.activeTerrain;

            if (playerTransform == null)
            {
                GameObject playerGo = GameObject.Find("Player");
                if (playerGo != null)
                    playerTransform = playerGo.transform;
            }

            _mpb = new MaterialPropertyBlock();
            BuildLowPolyBladeMesh();
            EnsureTerrainColorMap();

            if (placementCompute != null)
                _kernelId = placementCompute.FindKernel("CSMain");

            EnsureBuffers(ComputeRequiredGridDim());
        }

        private void OnDisable()
        {
            ActiveRenderers.Remove(this);
            ReleaseBuffers();
            DestroySafe(ref _bladeMesh);
            DestroySafe(ref _bakedTerrainColorMap);
            _mpb = null;
        }

        private void LateUpdate()
        {
            if (targetTerrain == null || targetTerrain.terrainData == null || placementCompute == null || _kernelId < 0 || grassMaterial == null)
                return;

            if (_bladeMesh == null || _builtSegments != bladeSegments || _builtBlades != bladesPerClump)
                BuildLowPolyBladeMesh();

            Camera cam = ResolveActiveCamera();
            if (cam == null)
                return;

            int gridDim = ComputeRequiredGridDim();
            if (gridDim != _allocatedGridDim || _visibleBuffer == null || _argsBuffer == null)
                EnsureBuffers(gridDim);

            if (_visibleBuffer == null || _argsBuffer == null)
                return;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            TerrainData td = targetTerrain.terrainData;
            Vector3 terrainPos = targetTerrain.transform.position;
            Vector3 terrainSize = td.size;

            // Freeze grass wind outside Play Mode unless animateInEditMode is enabled
            float grassTime = (Application.isPlaying || animateInEditMode) ? Time.time : 0f;
            Shader.SetGlobalFloat(GrassTimeId, grassTime);

            if (playerTransform != null)
            {
                Vector3 p = playerTransform.position;
                Shader.SetGlobalVector(GrassInteractorPosId, new Vector4(p.x, p.y, p.z, playerBendRadius));
            }
            else
            {
                Shader.SetGlobalVector(GrassInteractorPosId, Vector4.zero);
            }

            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            for (int i = 0; i < 6; i++)
            {
                Vector3 n = _frustumPlanes[i].normal;
                _frustumPlaneVectors[i] = new Vector4(n.x, n.y, n.z, _frustumPlanes[i].distance);
            }
            Shader.SetGlobalVectorArray(GrassFrustumPlanesId, _frustumPlaneVectors);

            Vector3 camPos = cam.transform.position;
            float halfExtent = gridDim * cellSpacing * 0.5f;
            Vector2 gridOriginXZ = new Vector2(camPos.x - halfExtent, camPos.z - halfExtent);

            _visibleBuffer.SetCounterValue(0);

            Texture heightTex = td.heightmapTexture;
            Texture[] alphaTex = td.alphamapTextures;
            Texture splat0 = alphaTex != null && alphaTex.Length > 0 ? alphaTex[0] : Texture2D.whiteTexture;
            Texture splat1 = alphaTex != null && alphaTex.Length > 1 ? alphaTex[1] : Texture2D.blackTexture;

            placementCompute.SetTexture(_kernelId, TerrainHeightMapId, heightTex != null ? heightTex : Texture2D.blackTexture);
            placementCompute.SetTexture(_kernelId, TerrainSplatMap0Id, splat0);
            placementCompute.SetTexture(_kernelId, TerrainSplatMap1Id, splat1);
            placementCompute.SetBuffer(_kernelId, VisibleGrassBufferId, _visibleBuffer);

            placementCompute.SetVectorArray(FrustumPlanesId, _frustumPlaneVectors);
            placementCompute.SetVector(TerrainPosId, terrainPos);
            placementCompute.SetVector(TerrainSizeId, terrainSize);
            placementCompute.SetVector(CameraPosId, camPos);
            placementCompute.SetVector(GridOriginXZId, gridOriginXZ);
            placementCompute.SetInt(GridDimId, gridDim);
            placementCompute.SetFloat(CellSpacingId, cellSpacing);
            placementCompute.SetFloat(ThinStartDistanceId, thinStartDistance);
            placementCompute.SetFloat(FarDensityMinId, farDensityMin);
            placementCompute.SetFloat(MaxDrawDistanceId, maxDrawDistance);
            placementCompute.SetFloat(MinGrassWeightId, minGrassWeight);
            placementCompute.SetFloat(MaxNonGrassWeightId, maxNonGrassWeight);
            placementCompute.SetFloat(MinSlopeNormalYId, minSlopeNormalY);
            placementCompute.SetFloat(WaterLevelYId, waterLevelY);
            placementCompute.SetFloat(OcclusionMarginId, occlusionMargin);
            placementCompute.SetFloat(HeightmapUnpackScaleId, heightmapUnpackScale);

            bool rgPacked = heightTex != null &&
                (heightTex.graphicsFormat == GraphicsFormat.R8G8_UNorm ||
                 heightTex.graphicsFormat == GraphicsFormat.R8G8B8A8_UNorm);
            placementCompute.SetFloat(HeightmapIsRGPackedId, rgPacked ? 1.0f : 0.0f);
            placementCompute.SetInt(HeightmapResId, td.heightmapResolution);

            placementCompute.SetFloat(ClumpNoiseScaleId, clumpNoiseScale);
            placementCompute.SetFloat(ClumpThresholdId, clumpThreshold);
            placementCompute.SetFloat(HeightNoiseScaleId, heightNoiseScale);
            placementCompute.SetVector(WidthRangeId, new Vector4(widthRange.x, widthRange.y, 0f, 0f));
            placementCompute.SetVector(HeightRangeId, new Vector4(heightRange.x, heightRange.y, 0f, 0f));

            int threadGroups = Mathf.CeilToInt(gridDim / 8.0f);
            placementCompute.Dispatch(_kernelId, threadGroups, threadGroups, 1);

            ComputeBuffer.CopyCount(_visibleBuffer, _argsBuffer, 4);

            Vector4 invSize = new Vector4(
                terrainSize.x > 0.001f ? 1f / terrainSize.x : 0f,
                terrainSize.y > 0.001f ? 1f / terrainSize.y : 0f,
                terrainSize.z > 0.001f ? 1f / terrainSize.z : 0f,
                0f
            );

            Texture colorMap = terrainColorMapOverride != null ? terrainColorMapOverride : _bakedTerrainColorMap;
            _mpb.Clear();
            _mpb.SetBuffer(VisibleGrassBufferId, _visibleBuffer);
            _mpb.SetVector(TerrainPosId, terrainPos);
            _mpb.SetVector(InvTerrainSizeId, invSize);
            _mpb.SetFloat(MaxDrawDistanceId, maxDrawDistance);
            if (colorMap != null)
                _mpb.SetTexture(TerrainColorMapId, colorMap);

            Bounds drawBounds = new Bounds(
                terrainPos + new Vector3(terrainSize.x * 0.5f, terrainSize.y * 0.5f, terrainSize.z * 0.5f),
                terrainSize + new Vector3(0f, 16f, 0f)
            );

            Graphics.DrawMeshInstancedIndirect(_bladeMesh, 0, grassMaterial, drawBounds, _argsBuffer, 0, _mpb, ShadowCastingMode.Off, true, gameObject.layer, null);
        }

        private Camera ResolveActiveCamera()
        {
            if (Application.isPlaying)
                return Camera.main;

#if UNITY_EDITOR
            if (SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
                return SceneView.lastActiveSceneView.camera;
#endif
            return Camera.main;
        }

        private int ComputeRequiredGridDim()
        {
            float span = Mathf.Max(8f, maxDrawDistance * 2.0f + cellSpacing * 4f);
            int dim = Mathf.CeilToInt(span / Mathf.Max(0.12f, cellSpacing));
            return Mathf.Clamp(dim, 16, 768);
        }

        private void EnsureBuffers(int gridDim)
        {
            ReleaseBuffers();
            _allocatedGridDim = gridDim;
            int maxInstances = Mathf.Max(256, gridDim * gridDim);

            _visibleBuffer = new ComputeBuffer(maxInstances, InstanceStrideBytes, ComputeBufferType.Append);
            _argsBuffer = new ComputeBuffer(1, 5 * sizeof(uint), ComputeBufferType.IndirectArguments);

            uint[] args = new uint[5] { _bladeMesh != null ? _bladeMesh.GetIndexCount(0) : 0u, 0u, 0u, 0u, 0u };
            _argsBuffer.SetData(args);
        }

        private void ReleaseBuffers()
        {
            ReleaseBuffer(ref _visibleBuffer);
            ReleaseBuffer(ref _argsBuffer);
            _allocatedGridDim = 0;
        }

        private static void ReleaseBuffer(ref ComputeBuffer buf)
        {
            if (buf != null)
            {
                buf.Release();
                buf = null;
            }
        }

        /// <summary>
        /// Generates a procedural low-poly 3D tapered grass blade clump mesh.
        /// 2 segments = 3 triangles (5 verts) per blade; 3 segments = 5 triangles (7 verts) per blade.
        /// </summary>
        private void BuildLowPolyBladeMesh()
        {
            DestroySafe(ref _bladeMesh);

            int segs = Mathf.Clamp(bladeSegments, 2, 3);
            int clump = Mathf.Clamp(bladesPerClump, 1, 5);
            _builtSegments = segs;
            _builtBlades = clump;

            int vertsPerBlade = segs * 2 + 1;
            int trisPerBlade = (segs - 1) * 2 + 1;

            Vector3[] verts = new Vector3[clump * vertsPerBlade];
            Vector3[] norms = new Vector3[clump * vertsPerBlade];
            Vector2[] uvs = new Vector2[clump * vertsPerBlade];
            int[] tris = new int[clump * trisPerBlade * 3];

            float[] clumpHeights = { 1.00f, 0.72f, 0.88f, 0.56f, 0.80f };

            for (int b = 0; b < clump; b++)
            {
                float yaw = b * (360f / clump) + b * 23f;
                float radius = (clump > 1 && b > 0) ? (1.5f + (b % 2) * 0.9f) : 0f;
                Vector3 localOffset = radius > 0f
                    ? Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, radius)
                    : Vector3.zero;
                float bladeHeightScale = clumpHeights[b % clumpHeights.Length];
                float forwardCurve = (b % 2 == 0) ? 0.55f : 0.75f;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

                int vBase = b * vertsPerBlade;
                int tBase = b * trisPerBlade * 3;

                // Lower quad rings
                for (int s = 0; s < segs; s++)
                {
                    float t = (float)s / segs;
                    float halfW = Mathf.Lerp(0.5f, 0.12f, t);
                    float y = t * bladeHeightScale;
                    float z = t * t * forwardCurve;

                    Vector3 left = localOffset + rot * new Vector3(-halfW, y, z);
                    Vector3 right = localOffset + rot * new Vector3(halfW, y, z);

                    // Gently pinched normal for subtle 3D volume
                    Vector3 nL = rot * new Vector3(-0.35f, 0.35f, 0.87f).normalized;
                    Vector3 nR = rot * new Vector3( 0.35f, 0.35f, 0.87f).normalized;

                    verts[vBase + s * 2 + 0] = left;
                    verts[vBase + s * 2 + 1] = right;
                    norms[vBase + s * 2 + 0] = nL;
                    norms[vBase + s * 2 + 1] = nR;
                    uvs[vBase + s * 2 + 0] = new Vector2(0f, t);
                    uvs[vBase + s * 2 + 1] = new Vector2(1f, t);
                }

                // Pointed tapered tip vertex
                int tipIdx = vBase + segs * 2;
                verts[tipIdx] = localOffset + rot * new Vector3(0f, bladeHeightScale, forwardCurve * 1.15f);
                norms[tipIdx] = rot * new Vector3(0f, 0.55f, 0.83f).normalized;
                uvs[tipIdx] = new Vector2(0.5f, 1f);

                // Triangles for lower segments
                int triWrite = tBase;
                for (int s = 0; s < segs - 1; s++)
                {
                    int i0 = vBase + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;

                    tris[triWrite++] = i0; tris[triWrite++] = i2; tris[triWrite++] = i1;
                    tris[triWrite++] = i1; tris[triWrite++] = i2; tris[triWrite++] = i3;
                }

                // Top tip triangle
                int lastRing = vBase + (segs - 1) * 2;
                tris[triWrite++] = lastRing;
                tris[triWrite++] = tipIdx;
                tris[triWrite++] = lastRing + 1;
            }

            _bladeMesh = new Mesh { name = $"LowPolyGrassBlade_{segs}Seg_{clump}Clump" };
            _bladeMesh.vertices = verts;
            _bladeMesh.normals = norms;
            _bladeMesh.uv = uvs;
            _bladeMesh.triangles = tris;
            _bladeMesh.bounds = new Bounds(Vector3.up * 0.5f, new Vector3(2f, 2f, 2f));
        }

        private void EnsureTerrainColorMap()
        {
            if (terrainColorMapOverride != null || targetTerrain == null || targetTerrain.terrainData == null)
                return;

            DestroySafe(ref _bakedTerrainColorMap);

            TerrainData td = targetTerrain.terrainData;
            int res = 256;
            _bakedTerrainColorMap = new Texture2D(res, res, TextureFormat.RGBA32, true, false)
            {
                name = "RuntimeTerrainColorMap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            TerrainLayer[] layers = td.terrainLayers;
            int layerCount = layers != null ? layers.Length : 0;
            Color[] layerColors = new Color[layerCount];
            for (int i = 0; i < layerCount; i++)
                layerColors[i] = EstimateLayerColor(layers[i], i);

            int alphaW = td.alphamapWidth;
            int alphaH = td.alphamapHeight;
            float[,,] alphamaps = layerCount > 0 ? td.GetAlphamaps(0, 0, alphaW, alphaH) : null;

            Color[] pixels = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                int ay = Mathf.Clamp(Mathf.FloorToInt(((float)y / (res - 1)) * (alphaH - 1)), 0, alphaH - 1);
                for (int x = 0; x < res; x++)
                {
                    int ax = Mathf.Clamp(Mathf.FloorToInt(((float)x / (res - 1)) * (alphaW - 1)), 0, alphaW - 1);
                    Color sum = Color.black;
                    float wSum = 0f;
                    if (alphamaps != null)
                    {
                        for (int l = 0; l < layerCount; l++)
                        {
                            float w = alphamaps[ay, ax, l];
                            sum += layerColors[l] * w;
                            wSum += w;
                        }
                    }
                    pixels[y * res + x] = wSum > 0.001f ? (sum / wSum) : new Color(0.28f, 0.50f, 0.22f, 1f);
                }
            }

            _bakedTerrainColorMap.SetPixels(pixels);
            _bakedTerrainColorMap.Apply(true, true);
        }

        private static Color EstimateLayerColor(TerrainLayer layer, int index)
        {
            if (layer != null && layer.diffuseTexture != null)
            {
                Texture2D tex = layer.diffuseTexture;
                RenderTexture prev = RenderTexture.active;
                RenderTexture tmp = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, tmp);
                RenderTexture.active = tmp;
                Texture2D readTex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                readTex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                readTex.Apply(false, false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(tmp);

                Color[] c = readTex.GetPixels();
                DestroyImmediateCompat(readTex);
                if (c != null && c.Length > 0)
                {
                    Color avg = Color.black;
                    for (int i = 0; i < c.Length; i++) avg += c[i];
                    return avg / c.Length;
                }
            }

            switch (index)
            {
                case 0: return new Color(0.32f, 0.55f, 0.23f, 1f);
                case 1: return new Color(0.55f, 0.42f, 0.27f, 1f);
                case 2: return new Color(0.48f, 0.48f, 0.48f, 1f);
                default: return new Color(0.36f, 0.32f, 0.26f, 1f);
            }
        }

        private static void DestroyImmediateCompat(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static void DestroySafe<T>(ref T obj) where T : Object
        {
            if (obj != null)
            {
                if (Application.isPlaying)
                    Destroy(obj);
                else
                    DestroyImmediate(obj);
                obj = null;
            }
        }
    }
}
