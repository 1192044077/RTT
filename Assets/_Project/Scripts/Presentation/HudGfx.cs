using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 屏幕层 HUD 的公共基元：挂相机的 Quad、世界空间 TextMesh、按 FOV 换算半屏高度、暗角贴图。
    /// <para>
    /// 集中在这里的原因：战术滤镜、状态条、失败提示三者都要"贴在相机前面、按屏幕比例缩放"，
    /// 各写一遍 FOV / aspect 换算必然出现"改分辨率后某个元素错位"。颜色与文案仍由各组件自己决定。
    /// </para>
    /// <para>
    /// 全部只在初始化时调用（Awake），不进热路径；生成的资源由调用方在 OnDestroy 里销毁。
    /// </para>
    /// </summary>
    internal static class HudGfx
    {
        /// <summary>相机在给定深度处的半屏高度（世界单位）。宽高比另乘。</summary>
        internal static float HalfHeight(Camera camera, float depth)
        {
            if (camera == null) return 1f;
            return depth * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        /// <summary>创建一个朝向相机的 Quad。<paramref name="depth"/> 必须大于相机近裁剪面。</summary>
        internal static GameObject CreateQuad(string objectName, Transform parent, Material material, float depth)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objectName;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(0f, 0f, depth);

            // 图元自带 Collider：必须删掉，否则它会挡在相机前面吃掉鼠标射线。
            Collider primitiveCollider = quad.GetComponent<Collider>();
            if (primitiveCollider != null) Object.Destroy(primitiveCollider);

            var meshRenderer = quad.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            return quad;
        }

        /// <summary>
        /// 缩放为 1 时的文字世界高度。TextMesh 的字高 ≈ fontSize × characterSize / 10，
        /// 这里 48 × 0.2 = 0.96，即"缩放 1 时字高约 1 个世界单位"，由父级缩放控制最终大小。
        /// </summary>
        internal const float TextUnitHeight = 0.96f;

        /// <summary>创建世界空间文字（默认字高 ≈ 1 个世界单位）。</summary>
        internal static TextMesh CreateText(string objectName, Transform parent, Color color)
        {
            var host = new GameObject(objectName);
            host.transform.SetParent(parent, false);

            var text = host.AddComponent<TextMesh>();
            text.text = string.Empty;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            // fontSize 只决定字形贴图的采样分辨率（越大越清晰），世界尺寸靠 characterSize：
            // 取 0.2 使字高 ≈ 0.96 个单位。若写成 1，字高会变成 4.8 个单位（HUD 文字放大近 5 倍）。
            text.fontSize = 48;
            text.characterSize = 0.2f;
            text.color = color;

            // 2022 起内建 Arial 已移除，必须取 LegacyRuntime，否则 TextMesh 不显示任何东西。
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var meshRenderer = host.GetComponent<MeshRenderer>();
            if (meshRenderer != null && text.font != null)
            {
                // TextMesh 默认就会用字体自带材质；这里显式指一次只是为了让渲染器配置可控，
                // 字体取不到时保持 TextMesh 自己的默认值，避免把材质设成 null 变成品红。
                meshRenderer.sharedMaterial = text.font.material;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            return text;
        }

        /// <summary>
        /// 让文字高度正好占满屏幕高度的 <paramref name="screenHeightRatio"/>（0.04 ≈ 1080p 下 43px 行高）。
        /// <para>
        /// 之所以按"屏幕高度占比"而不是按"半个屏幕高度的比例"传参：后者乘出来的系数和
        /// <see cref="TextUnitHeight"/> 混在一起，很容易像之前那样把字放大五倍还看不出来。
        /// </para>
        /// </summary>
        internal static float TextScaleForScreenHeight(Camera camera, float depth, float screenHeightRatio)
        {
            float screenHeight = HalfHeight(camera, depth) * 2f;
            return screenHeight * Mathf.Max(0.0001f, screenHeightRatio) / TextUnitHeight;
        }

        /// <summary>
        /// 生成"中心透明、四周不透明"的方形 alpha 贴图（颜色交给材质）。
        /// <paramref name="innerRadius"/> 是开始变暗的归一化半径（0 = 从中心就开始，1 = 只有四角变暗）。
        /// </summary>
        internal static Texture2D CreateVignetteTexture(int size, float innerRadius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HudVignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float maxDistance = half * 1.4142f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) / maxDistance;

                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(innerRadius, 1f, distance));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
