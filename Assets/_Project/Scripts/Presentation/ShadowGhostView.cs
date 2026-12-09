using RTT.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 单个英雄的幽灵预览视觉：半透明残影 + 虚线 + 落点圆环。
    /// <para>
    /// 残影显形时对英雄身上<b>全部</b> <see cref="SkinnedMeshRenderer"/> 各调一次 <c>BakeMesh</c>，
    /// 把那一刻的姿势固化成普通网格再半透明显示。必须烘全部：这套低模把头和身体拆成
    /// <c>head-mesh</c> / <c>body-mesh</c> 两个蒙皮网格，只烘第一个会得到"无头躯干"，
    /// 两名英雄的剪影于是长得一模一样、也完全不像模型。
    /// </para>
    /// <para>
    /// 各个分身的本地变换在创建时按"相对视觉根"算好，残影根对齐视觉根后即可与本体完全重合，
    /// 因此每帧只更新残影根一个 Transform，零额外开销。
    /// </para>
    /// <para>没有拿到模型时自动退回白盒胶囊，保证旧场景不会白屏。</para>
    /// </summary>
    internal sealed class ShadowGhostView
    {
        private const float GhostHeight = 1.8f;
        private const float GhostRadius = 0.35f;
        private const float RingRadius = 0.45f;
        private const int RingSegments = 40;
        private const float DashLength = 0.4f;
        private const float GroundOffset = 0.06f;
        private const float LineHeight = 1f;

        /// <summary>一个蒙皮网格对应的残影分身。</summary>
        private sealed class Part
        {
            public SkinnedMeshRenderer Source;
            public MeshFilter Filter;
            public Mesh Mesh;
        }

        private readonly GameObject _ghost;
        private readonly Part[] _parts;
        private readonly LineRenderer _line;
        private readonly LineRenderer _ring;

        private readonly Material _ghostMaterial;
        private readonly Material _lineMaterial;
        private readonly Material _ringMaterial;

        /// <summary>视觉根（模型根）：残影整体的位置、朝向、缩放都对它取样。</summary>
        private Transform _visualRoot;

        internal ShadowGhostView(HeroId hero, Color color, Transform parent, SkinnedMeshRenderer[] sources)
        {
            _ghostMaterial = WhiteBoxVisuals.CreateTransparentMaterial(color);
            _lineMaterial = PresentationLines.CreateLineMaterial(color, true);
            _ringMaterial = PresentationLines.CreateLineMaterial(color, false);

            if (sources != null && sources.Length > 0)
            {
                _parts = new Part[sources.Length];
                _visualRoot = FindVisualRoot(sources[0]);
                _ghost = CreateModelGhost(hero, sources);
            }
            else
            {
                _parts = null;
                _ghost = CreateCapsuleGhost(hero);
            }

            _line = PresentationLines.CreateLine($"ShadowLine_{hero}", parent, 0.05f, _lineMaterial, 2, false);
            _ring = PresentationLines.CreateLine($"ShadowRing_{hero}", parent, 0.045f, _ringMaterial, RingSegments, true);

            SetVisible(false);
        }

        /// <summary>显示 / 隐藏整组视觉。</summary>
        internal void SetVisible(bool visible)
        {
            if (_ghost != null) _ghost.SetActive(visible);
            if (_line != null) _line.gameObject.SetActive(visible);
            if (_ring != null) _ring.gameObject.SetActive(visible);
        }

        /// <summary>把本体当前姿势烘进各分身网格。每次重新显形都要重烘，姿势才不会过期。</summary>
        internal void CapturePose()
        {
            if (_parts == null) return;

            for (int i = 0; i < _parts.Length; i++)
            {
                Part part = _parts[i];
                if (part == null || part.Source == null || part.Filter == null) continue;

                if (part.Mesh == null)
                {
                    part.Mesh = new Mesh
                    {
                        name = $"ShadowGhostBaked_{part.Source.name}",
                        hideFlags = HideFlags.DontSave,
                    };
                }

                // BakeMesh 结果在 SMR 的本地空间；分身的变换已经是"相对视觉根"的偏移，可直接挂上。
                part.Source.BakeMesh(part.Mesh);
                part.Filter.sharedMesh = part.Mesh;
            }
        }

        /// <summary>把残影放到目标位、连线指向英雄。<paramref name="bob"/> 是悬浮偏移。</summary>
        internal void Apply(Vector3 heroPosition, Vector3 targetPosition, float bob)
        {
            if (_ghost != null)
            {
                if (_visualRoot != null)
                {
                    // 模型残影：脚底贴目标点（模型 pivot 在脚底），朝向与缩放跟本体一致，
                    // 各分身再叠加创建时算好的相对偏移，整体形状就和本体完全重合。
                    _ghost.transform.SetPositionAndRotation(
                        targetPosition + Vector3.up * bob,
                        _visualRoot.rotation);
                    _ghost.transform.localScale = _visualRoot.lossyScale;
                }
                else
                {
                    _ghost.transform.position = targetPosition + Vector3.up * (GhostHeight * 0.5f + bob);
                }
            }

            PresentationLines.SetDashedSegment(
                _line,
                heroPosition + Vector3.up * LineHeight,
                targetPosition + Vector3.up * LineHeight,
                DashLength);

            PresentationLines.SetCircle(_ring, targetPosition, RingRadius, GroundOffset);
        }

        /// <summary>销毁全部运行时资源。</summary>
        internal void Dispose()
        {
            if (_ghost != null) Object.Destroy(_ghost);
            if (_line != null) Object.Destroy(_line.gameObject);
            if (_ring != null) Object.Destroy(_ring.gameObject);

            if (_parts != null)
            {
                for (int i = 0; i < _parts.Length; i++)
                {
                    if (_parts[i] != null && _parts[i].Mesh != null) Object.Destroy(_parts[i].Mesh);
                }
            }

            if (_ghostMaterial != null) Object.Destroy(_ghostMaterial);
            if (_lineMaterial != null) Object.Destroy(_lineMaterial);
            if (_ringMaterial != null) Object.Destroy(_ringMaterial);
        }

        /// <summary>模型残影：一个空根 + 每个蒙皮网格一个分身节点，等 <see cref="CapturePose"/> 填网格。</summary>
        private GameObject CreateModelGhost(HeroId hero, SkinnedMeshRenderer[] sources)
        {
            var root = new GameObject($"ShadowGhost_{hero}");

            // 低模通常把头/身拆成两个蒙皮网格；只找到 1 个时提醒一句，免得又出现"无头剪影"。
            if (sources.Length == 1)
            {
                Debug.LogWarning($"[ShadowGhost] {hero} 只找到 1 个 SkinnedMeshRenderer，残影可能缺部件。", root);
            }

            for (int i = 0; i < sources.Length; i++)
            {
                SkinnedMeshRenderer source = sources[i];
                if (source == null) continue;

                var partObject = new GameObject($"Part_{source.name}");
                partObject.transform.SetParent(root.transform, false);
                ApplyRelativeTransform(partObject.transform, source.transform);

                var filter = partObject.AddComponent<MeshFilter>();
                filter.sharedMesh = null;

                var renderer = partObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _ghostMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                _parts[i] = new Part { Source = source, Filter = filter };
            }

            return root;
        }

        /// <summary>把分身摆到"蒙皮网格相对视觉根"的偏移上，残影根一对齐视觉根就完全重合。</summary>
        private void ApplyRelativeTransform(Transform part, Transform source)
        {
            if (_visualRoot == null || source == _visualRoot)
            {
                part.localPosition = Vector3.zero;
                part.localRotation = Quaternion.identity;
                part.localScale = Vector3.one;
                return;
            }

            part.localPosition = _visualRoot.InverseTransformPoint(source.position);
            part.localRotation = Quaternion.Inverse(_visualRoot.rotation) * source.rotation;
            part.localScale = DivideScale(source.lossyScale, _visualRoot.lossyScale);
        }

        private static Vector3 DivideScale(Vector3 value, Vector3 divider)
        {
            return new Vector3(
                SafeDivide(value.x, divider.x),
                SafeDivide(value.y, divider.y),
                SafeDivide(value.z, divider.z));
        }

        private static float SafeDivide(float value, float divider)
        {
            return Mathf.Abs(divider) < 0.0001f ? value : value / divider;
        }

        /// <summary>残影整体的参照物：模型上的 Animator 节点（没有就用蒙皮网格自身）。</summary>
        private static Transform FindVisualRoot(SkinnedMeshRenderer source)
        {
            Animator animator = source.GetComponentInParent<Animator>();
            return animator != null ? animator.transform : source.transform;
        }

        /// <summary>白盒兜底：一个去碰撞体的半透明胶囊（原始高度 2、半径 0.5 → 缩放到身高 1.8 / 半径 0.35）。</summary>
        private GameObject CreateCapsuleGhost(HeroId hero)
        {
            GameObject ghost = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            ghost.name = $"ShadowGhost_{hero}";

            Collider primitiveCollider = ghost.GetComponent<Collider>();
            if (primitiveCollider != null) Object.Destroy(primitiveCollider);

            ghost.transform.localScale = new Vector3(GhostRadius * 2f, GhostHeight * 0.5f, GhostRadius * 2f);

            var meshRenderer = ghost.GetComponent<MeshRenderer>();
            if (meshRenderer != null && _ghostMaterial != null)
            {
                meshRenderer.sharedMaterial = _ghostMaterial;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            return ghost;
        }
    }
}
