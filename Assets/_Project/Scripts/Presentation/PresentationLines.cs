using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 表现层的线 / 圆环基建：运行时生成虚线贴图、创建 URP 兼容的线材质、写入圆环与虚线段。
    /// <para>
    /// 为什么虚线用"贴图平铺"而不是多段折线：<see cref="LineRenderer"/> 是一条连续折线，
    /// 想画出断开效果只能靠贴图 alpha（或用 N 个 LineRenderer，一条线就要 20+ 个对象）。
    /// 这里生成一张 8×1 的"半实半虚"贴图，配合 Stretch 模式与 textureScale.x = 段数，
    /// 一条线仍然只有 1 个 draw call。
    /// </para>
    /// <para>
    /// 所有方法零分配：圆环每帧只改 <c>SetPosition</c>，贴图只在首次访问时生成一次。
    /// </para>
    /// </summary>
    internal static class PresentationLines
    {
        private const int DashPixels = 8;

        private static Texture2D _dashTexture;

        /// <summary>半实半虚的 1D 贴图（前 4 px 不透明、后 4 px 透明），全局共用一份。</summary>
        private static Texture2D DashTexture
        {
            get
            {
                if (_dashTexture != null) return _dashTexture;

                _dashTexture = new Texture2D(DashPixels, 1, TextureFormat.RGBA32, false)
                {
                    name = "PresentationDash",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.DontSave,
                };

                for (int i = 0; i < DashPixels; i++)
                {
                    _dashTexture.SetPixel(i, 0, i < DashPixels / 2 ? Color.white : new Color(1f, 1f, 1f, 0f));
                }

                _dashTexture.Apply();
                return _dashTexture;
            }
        }

        /// <summary>创建线材质；dashed 为 true 时挂上虚线贴图。材质由调用方负责销毁。</summary>
        internal static Material CreateLineMaterial(Color color, bool dashed)
        {
            Material material = WhiteBoxVisuals.CreateTransparentMaterial(color);
            if (material == null) return null;

            material.name = dashed ? "PresentationDashedLine" : "PresentationLine";
            WhiteBoxVisuals.SetTwoSided(material);
            if (!dashed) return material;

            Texture2D texture = DashTexture;
            if (texture == null) return material;

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);

            return material;
        }

        /// <summary>创建一条世界空间的线；loop 为 true 时用 <paramref name="positionCount"/> 个点画闭合圆环。</summary>
        internal static LineRenderer CreateLine(
            string objectName,
            Transform parent,
            float width,
            Material material,
            int positionCount,
            bool loop)
        {
            var host = new GameObject(objectName);
            if (parent != null) host.transform.SetParent(parent, false);

            var line = host.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = Mathf.Max(2, positionCount);
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = material;

            // Stretch 模式把整条线映射到 UV 0–1，再靠 textureScale 平铺成虚线段数；
            // 用 Tile 模式的话 UV 由"距离 / 线宽"决定，段数会随线宽漂移。
            line.textureMode = LineTextureMode.Stretch;

            return line;
        }

        /// <summary>把圆环写到 <paramref name="center"/> 周围（贴地，抬高 <paramref name="heightOffset"/> 防 Z-Fighting）。</summary>
        internal static void SetCircle(LineRenderer line, Vector3 center, float radius, float heightOffset)
        {
            if (line == null) return;

            int count = line.positionCount;
            if (count < 2 || radius <= 0f) return;

            float step = Mathf.PI * 2f / count;
            float y = center.y + heightOffset;

            for (int i = 0; i < count; i++)
            {
                float angle = i * step;
                line.SetPosition(i, new Vector3(
                    center.x + Mathf.Cos(angle) * radius,
                    y,
                    center.z + Mathf.Sin(angle) * radius));
            }
        }

        /// <summary>
        /// 把两点之间的线设成虚线。<paramref name="dashWorldLength"/> 是单段实线的长度（米），
        /// 贴图一个周期 = 一实一虚，所以平铺次数取 距离 / (dash × 2)。
        /// </summary>
        internal static void SetDashedSegment(LineRenderer line, Vector3 from, Vector3 to, float dashWorldLength)
        {
            if (line == null) return;

            if (line.positionCount != 2) line.positionCount = 2;

            line.SetPosition(0, from);
            line.SetPosition(1, to);

            Material material = line.sharedMaterial;
            if (material == null) return;

            float period = Mathf.Max(0.05f, dashWorldLength * 2f);
            var scale = new Vector2(Mathf.Max(1f, Vector3.Distance(from, to) / period), 1f);

            // URP 用 _BaseMap，内置管线用 _MainTex；两套都写，免得换管线后虚线变成实线。
            if (material.HasProperty("_BaseMap")) material.SetTextureScale("_BaseMap", scale);
            if (material.HasProperty("_MainTex")) material.SetTextureScale("_MainTex", scale);
        }
    }
}
