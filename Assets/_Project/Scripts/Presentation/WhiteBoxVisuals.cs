using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 白盒视觉的公共工具：运行时生成圆盘、创建/切换透明材质、统一设置颜色。
    /// 集中在这里的原因是 URP 与内置管线的透明属性完全不同（_Surface + 关键字 vs _Mode + Blend），
    /// 分散到各反馈脚本里会重复且容易漏配关键字，导致"设了 alpha 却不透明"。
    /// </summary>
    internal static class WhiteBoxVisuals
    {
        // Resources 下的自有着色器会随包体必进构建；Shader.Find 的 URP/Unlit 会被构建剥离。
        private const string ResourceShaderName = "WhiteBoxUnlit";
        private const int CullOff = 0;

        private static Shader _unlitShader;
        private static bool _shaderWarned;

        private static Shader UnlitShader
        {
            get
            {
                if (_unlitShader != null) return _unlitShader;

                _unlitShader = Resources.Load<Shader>(ResourceShaderName);
                if (_unlitShader == null) _unlitShader = Shader.Find("RTT/WhiteBoxUnlit");
                if (_unlitShader == null) _unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (_unlitShader == null) _unlitShader = Shader.Find("Unlit/Color");
                if (_unlitShader == null) _unlitShader = Shader.Find("Standard");

                if (_unlitShader == null && !_shaderWarned)
                {
                    _shaderWarned = true;
                    Debug.LogWarning("[WhiteBoxVisuals] 找不到可用的 Unlit / Standard 着色器，白盒视觉将被跳过。");
                }

                return _unlitShader;
            }
        }

        /// <summary>创建一份透明材质（URP 优先，回退内置管线）。</summary>
        internal static Material CreateTransparentMaterial(Color color)
        {
            Shader shader = UnlitShader;
            if (shader == null) return null;

            var material = new Material(shader)
            {
                name = "WhiteBoxTransparent",
            };

            SetTransparent(material, true);
            SetColor(material, color);
            return material;
        }

        /// <summary>线 / 圆环是单面展开的四边形，渲染时关闭背面剔除避免从背面看消失。</summary>
        internal static void SetTwoSided(Material material)
        {
            if (material == null || !material.HasProperty("_Cull")) return;
            material.SetFloat("_Cull", CullOff);
        }

        /// <summary>在"不透明 / 透明"之间切换材质。切换只发生在状态边沿，不是每帧。</summary>
        internal static void SetTransparent(Material material, bool transparent)
        {
            if (material == null) return;

            // URP Lit / Unlit
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", transparent ? 1f : 0f);
                material.SetFloat("_Blend", 0f); // 0 = Alpha 混合

                if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

                material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
                material.SetInt("_SrcBlend", (int)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                material.SetInt("_DstBlend", (int)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                material.SetInt("_ZWrite", transparent ? 0 : 1);
                material.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
                return;
            }

            // 内置 Standard
            if (material.HasProperty("_Mode"))
            {
                material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
                material.SetFloat("_Mode", transparent ? 3f : 0f); // 3 = Transparent
                material.SetInt("_SrcBlend", (int)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                material.SetInt("_DstBlend", (int)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                material.SetInt("_ZWrite", transparent ? 0 : 1);

                if (transparent) material.EnableKeyword("_ALPHABLEND_ON");
                else material.DisableKeyword("_ALPHABLEND_ON");

                material.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            }
        }

        /// <summary>设置颜色：同时兼容 URP 的 _BaseColor 与内置的 _Color。</summary>
        internal static void SetColor(Material material, Color color)
        {
            if (material == null) return;

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        /// <summary>读取材质当前颜色。</summary>
        internal static Color GetColor(Material material)
        {
            if (material == null) return Color.white;

            if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
            if (material.HasProperty("_Color")) return material.GetColor("_Color");
            return Color.white;
        }

        /// <summary>生成一个贴地圆盘。会销毁自带 Collider，确保它不参与任何物理或射线判定。</summary>
        internal static GameObject CreateDisc(string objectName, float diameter, float thickness, Material material)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = objectName;

            Collider primitiveCollider = disc.GetComponent<Collider>();
            if (primitiveCollider != null)
            {
                Object.Destroy(primitiveCollider);
            }

            // Cylinder 原始高度为 2，所以 y 缩放取厚度的一半。
            disc.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter);

            if (material != null)
            {
                var meshRenderer = disc.GetComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            return disc;
        }
    }
}
