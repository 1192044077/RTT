using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 把场景里的武器模型挂到角色骨骼上（运行时改父节点，让武器跟着动画走）。
    /// <para>
    /// 低模的骨骼节点不常驻编辑模式，武器又需要人来摆位对齐，所以统一在进 Play 时"吸"到手上。
    /// 这套低模只有 <c>root / torso / head / arm-left / arm-right / leg-left / leg-right</c>，
    /// <b>没有手部骨骼</b>，pivot 落在肩/臂根上，要用 <see cref="_localPosition"/> 推到手腕。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeaponAttachment : MonoBehaviour
    {
        /// <summary>持武器的手。</summary>
        public enum HandSide
        {
            /// <summary>主手（剑、匕首）。</summary>
            Right = 0,

            /// <summary>副手（弓）。</summary>
            Left = 1,
        }

        /// <summary>没有手部骨骼，只能退到手臂骨骼。</summary>
        private static readonly string[] RightHandBones =
        {
            "handright", "handr", "righthand", "wristright", "armright", "forearmright", "lowerarmright",
        };

        private static readonly string[] LeftHandBones =
        {
            "handleft", "handl", "lefthand", "wristleft", "armleft", "forearmleft", "lowerarmleft",
        };

        [Header("挂接目标")]
        [SerializeField]
        [Tooltip("要挂上去的武器模型。挂在英雄根下当普通子物体摆放即可。")]
        private Transform _weapon;

        [SerializeField, Tooltip("角色模型根（挂 Animator 那一层）。留空时自动取子级的 Animator。")]
        private Transform _visual;

        [SerializeField, Tooltip("持武器的手：Right = 主手（剑、匕首），Left = 副手（弓）。")]
        private HandSide _hand = HandSide.Right;

        [SerializeField]
        [Tooltip("直接指定骨骼节点，可留空。留空则按下面的名字 / 内置候选表自动查找。")]
        private Transform _bone;

        [SerializeField]
        [Tooltip("骨骼节点名，留空 = 按手侧自动找（这套低模是 arm-right / arm-left）。")]
        private string _boneName = "";

        [Header("本地修正（进 Play 调好后用组件右键菜单打印数值）")]
        [SerializeField, Tooltip("相对骨骼的位置偏移。pivot 在肩上，通常需要往手心方向推 0.3~0.6。")]
        private Vector3 _localPosition;

        [SerializeField, Tooltip("相对骨骼的旋转偏移（度）。剑刃朝前、弓面朝前都要靠它校正。")]
        private Vector3 _localEulerAngles;

        [SerializeField, Min(0.0001f), Tooltip("武器缩放倍数（在模型原始缩放上再乘）。")]
        private float _localScale = 1f;

        [Header("自保选项")]
        [SerializeField, Tooltip("挂接时关闭武器上的碰撞体，避免干扰点击选中与技能射线。")]
        private bool _disableColliders = true;

        private Transform _originalParent;
        private Vector3 _originalLocalPosition;
        private Quaternion _originalLocalRotation;
        private Vector3 _originalLocalScale;
        private int _originalLayer = -1;

        /// <summary>挂接是否成功（武器与骨骼都解析到了）。</summary>
        public bool IsAttached { get; private set; }

        /// <summary>实际挂上去的骨骼，未挂接时为 null。供调试与后续换武器复用。</summary>
        public Transform AttachedBone { get; private set; }

        private void Start()
        {
            // 放在 Start 而不是 Awake：模型由驱动在 Awake 里实例化挂接，
            // 骨骼层级要等那一轮结束才稳定。
            Attach();
        }

        /// <summary>执行挂接。重复调用安全。</summary>
        public void Attach()
        {
            if (_weapon == null)
            {
                Debug.LogWarning($"[WeaponAttachment] {name} 没有指定武器模型，跳过挂接。", this);
                return;
            }

            Transform visual = ResolveVisual();
            Transform bone = ResolveBone(visual);

            if (bone == null)
            {
                Debug.LogWarning(
                    $"[WeaponAttachment] {name} 在 {(visual != null ? visual.name : "模型")} 下找不到" +
                    $"{(_hand == HandSide.Left ? "左手" : "右手")}骨骼，武器保持原位。", this);
                return;
            }

            CaptureOriginalStateOnce();

            _weapon.SetParent(bone, false);
            _weapon.localPosition = _localPosition;
            _weapon.localRotation = Quaternion.Euler(_localEulerAngles);
            _weapon.localScale = _originalLocalScale * _localScale;

            // 跟模型同层：武器原本挂在角色根下（Hero 层），模型却在 XRayHero / XRayGuard 层。
            // 不跟着改层的话，人躲墙后 / 草丛里出剪影时，武器会「正常渲染」穿出来。
            if (_originalLayer < 0) _originalLayer = _weapon.gameObject.layer;
            SetLayerRecursively(_weapon, bone.gameObject.layer);

            if (_disableColliders) DisableColliders(_weapon);

            AttachedBone = bone;
            IsAttached = true;
        }

        /// <summary>把武器放回挂接前的位置（换装、死亡解体等场景可用）。</summary>
        public void Detach()
        {
            if (!IsAttached || _weapon == null) return;

            _weapon.SetParent(_originalParent, false);
            _weapon.localPosition = _originalLocalPosition;
            _weapon.localRotation = _originalLocalRotation;
            _weapon.localScale = _originalLocalScale;

            if (_originalLayer >= 0)
            {
                SetLayerRecursively(_weapon, _originalLayer);
                _originalLayer = -1;
            }

            AttachedBone = null;
            IsAttached = false;
        }

        /// <summary>进 Play 拖好武器后右键选此项，Console 打印当前数值，复制回上方字段即可。</summary>
        [ContextMenu("打印当前本地变换（调好后复制到上方字段）")]
        private void LogCurrentTransform()
        {
            if (_weapon == null)
            {
                Debug.LogWarning("[WeaponAttachment] 没有指定武器模型。", this);
                return;
            }

            Debug.Log(
                $"[WeaponAttachment] {name} → localPosition {Fmt(_weapon.localPosition)} / " +
                $"localEulerAngles {Fmt(_weapon.localEulerAngles)} / localScale {Fmt(_weapon.localScale)}", this);
        }

        private static string Fmt(Vector3 v) => $"({v.x:F3}, {v.y:F3}, {v.z:F3})";

        private void CaptureOriginalStateOnce()
        {
            if (_originalParent != null) return;

            _originalParent = _weapon.parent;
            _originalLocalPosition = _weapon.localPosition;
            _originalLocalRotation = _weapon.localRotation;
            _originalLocalScale = _weapon.localScale;
        }

        private Transform ResolveVisual()
        {
            if (_visual != null) return _visual;

            Animator animator = GetComponentInChildren<Animator>(true);
            if (animator == null) animator = GetComponentInParent<Animator>();

            return animator != null ? animator.transform : transform;
        }

        private Transform ResolveBone(Transform visual)
        {
            if (_bone != null) return _bone;
            if (visual == null) return null;

            if (!string.IsNullOrEmpty(_boneName))
            {
                Transform named = FindByName(visual, Normalize(_boneName));
                if (named != null) return named;
            }

            string[] candidates = _hand == HandSide.Left ? LeftHandBones : RightHandBones;

            for (int i = 0; i < candidates.Length; i++)
            {
                Transform found = FindByName(visual, candidates[i]);
                if (found != null) return found;
            }

            // 抖到底：整套骨骼一个都没匹配上时，把候选表降级成"包含匹配"，
            // 兼容带着自定义前缀（如 Bone_ / Bip01）的模型。
            for (int i = 0; i < candidates.Length; i++)
            {
                Transform found = FindByPartial(visual, candidates[i]);
                if (found != null) return found;
            }

            return null;
        }

        private static Transform FindByName(Transform root, string normalized)
        {
            if (Normalize(root.name) == normalized) return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindByName(root.GetChild(i), normalized);
                if (found != null) return found;
            }

            return null;
        }

        private static Transform FindByPartial(Transform root, string partial)
        {
            if (Normalize(root.name).Contains(partial)) return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindByPartial(root.GetChild(i), partial);
                if (found != null) return found;
            }

            return null;
        }

        /// <summary>去掉 mixamorig: 前缀与分隔符，统一小写，便于跨命名规范比对。</summary>
        private static string Normalize(string raw)
        {
            return raw.ToLowerInvariant()
                .Replace("mixamorig:", string.Empty)
                .Replace("_", string.Empty)
                .Replace("-", string.Empty)
                .Replace(" ", string.Empty)
                .Replace(".", string.Empty);
        }

        private static void DisableColliders(Transform root)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);

            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }
        }

        /// <summary>整棵子树改层（武器低模常有多个子网格）。</summary>
        private static void SetLayerRecursively(Transform root, int layer)
        {
            if (root.gameObject.layer != layer) root.gameObject.layer = layer;

            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursively(root.GetChild(i), layer);
            }
        }
    }
}
