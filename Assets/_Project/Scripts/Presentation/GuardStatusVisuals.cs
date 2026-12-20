using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    internal static class GuardStatusVisuals
    {
        private const float MarkHeight = 0.3f;
        private const float BarWidth = 0.9f;
        private const float BarThickness = 0.06f;

        internal static TextMesh CreateMark(Transform parent)
        {
            var markObject = new GameObject("Mark");
            markObject.transform.SetParent(parent, false);
            markObject.transform.localPosition = Vector3.up * MarkHeight;

            var mark = markObject.AddComponent<TextMesh>();
            mark.text = string.Empty;
            mark.anchor = TextAnchor.MiddleCenter;
            mark.alignment = TextAlignment.Center;
            mark.fontSize = 64;
            mark.characterSize = 0.14f;
            mark.color = Color.white;

            // 2022 起内建 Arial 已移除，必须取 LegacyRuntime，否则 TextMesh 不显示任何东西。
            mark.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            return mark;
        }

        internal static LineRenderer CreateBar(Material material, Transform parent, string name, Vector3 localOffset)
        {
            var barObject = new GameObject(name);
            barObject.transform.SetParent(parent, false);
            barObject.transform.localPosition = localOffset;

            var line = barObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.startWidth = BarThickness;
            line.endWidth = BarThickness;
            line.sharedMaterial = material;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;

            return line;
        }

        internal static void UpdateBar(LineRenderer track, LineRenderer fill, float normalized,
            Color trackColor, Color fillColor)
        {
            float half = BarWidth * 0.5f;

            track.startColor = trackColor;
            track.endColor = trackColor;
            track.SetPosition(0, new Vector3(-half, 0f, 0f));
            track.SetPosition(1, new Vector3(half, 0f, 0f));

            fillColor.a = 0.9f;

            fill.startColor = fillColor;
            fill.endColor = fillColor;
            fill.SetPosition(0, new Vector3(-half, 0f, 0f));

            // 至少留一小段：警戒刚过阈值时宽度接近 0，两点重合的 LineRenderer 会被剔掉，
            // 看起来像"只有底槽、没有填充"，会让人误判成进度条坏了。
            float fillWidth = Mathf.Max(BarWidth * normalized, BarThickness);
            fill.SetPosition(1, new Vector3(-half + fillWidth, 0f, 0f));
        }
    }
}
