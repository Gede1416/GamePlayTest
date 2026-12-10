using UnityEngine;
using UnityEngine.Rendering;

namespace SRPBatcherTest
{
    public sealed class SRPBatcherDemo : MonoBehaviour
    {
        [SerializeField] private RenderPipelineAsset pipeline;
        [SerializeField] private Shader matrixShader;
        [SerializeField] private Mesh cube;
        [SerializeField] private Camera matrixCamera;

        private const int Side = 64;
        private const string AlternateTint = "_ALTERNATE_TINT";
        private readonly Material[] materials = new Material[Side * Side];
        private RenderPipelineAsset previousPipeline;
        private bool previousBatching;
        private bool mixedVariants;
        private bool showHelp = true;

        private void Awake()
        {
            previousPipeline = QualitySettings.renderPipeline;
            previousBatching = GraphicsSettings.useScriptableRenderPipelineBatching;
            QualitySettings.renderPipeline = pipeline;
            GraphicsSettings.useScriptableRenderPipelineBatching = true;
            matrixCamera.orthographicSize = (Side / 2f + 2f) / Mathf.Min(1f, matrixCamera.aspect);
            BuildMatrix();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetMixedVariants(false);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetMixedVariants(true);
            if (Input.GetKeyDown(KeyCode.B))
                GraphicsSettings.useScriptableRenderPipelineBatching = !GraphicsSettings.useScriptableRenderPipelineBatching;
            if (Input.GetKeyDown(KeyCode.H)) showHelp = !showHelp;
        }

        private void OnGUI()
        {
            if (!showHelp) return;
            string mode = mixedVariants ? "2  Alternating shader variants" : "1  Material diversity";
            string batching = GraphicsSettings.useScriptableRenderPipelineBatching ? "ON" : "OFF";
            GUI.Box(new Rect(8, 8, 390, 64),
                $"{mode}    |    SRP Batcher {batching}\n4096 cubes / 4096 materials / 1 mesh\n[1/2] Demo    [B] SRP Batcher    [H] Hide panel");
        }

        private void OnDestroy()
        {
            QualitySettings.renderPipeline = previousPipeline;
            GraphicsSettings.useScriptableRenderPipelineBatching = previousBatching;
            foreach (Material material in materials) Destroy(material);
        }

        private void BuildMatrix()
        {
            for (int row = 0; row < Side; row++)
            {
                for (int col = 0; col < Side; col++)
                {
                    var material = new Material(matrixShader);
                    material.SetColor("_BaseColor", Color.HSVToRGB(col / (float)Side, 0.7f, 0.45f + 0.55f * row / (Side - 1)));
                    // 两种模式都逐行提交，避免不透明排序把两种变体重新聚在一起。
                    material.renderQueue = (int)RenderQueue.Geometry + row;
                    materials[row * Side + col] = material;

                    var tile = new GameObject($"Cube {row},{col}");
                    tile.transform.SetParent(transform, false);
                    tile.transform.localPosition = new Vector3(col - (Side - 1) * 0.5f, 0, row - (Side - 1) * 0.5f);
                    tile.transform.localScale = Vector3.one * 0.92f;
                    tile.AddComponent<MeshFilter>().sharedMesh = cube;
                    var meshRenderer = tile.AddComponent<MeshRenderer>();
                    meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    meshRenderer.receiveShadows = false;
                    meshRenderer.sharedMaterial = material;
                }
            }
        }

        private void SetMixedVariants(bool mixed)
        {
            if (mixed == mixedVariants) return;
            mixedVariants = mixed;
            for (int row = 1; row < Side; row += 2)
            {
                for (int col = 0; col < Side; col++)
                {
                    Material material = materials[row * Side + col];
                    if (mixed) material.EnableKeyword(AlternateTint);
                    else material.DisableKeyword(AlternateTint);
                }
            }
        }
    }
}
