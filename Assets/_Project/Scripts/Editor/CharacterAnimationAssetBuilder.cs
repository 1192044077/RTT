using System.Collections.Generic;
using System.IO;
using RTT.Data;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 从三个低模 FBX 里按 take 名提取动画片段，生成/更新三份 <see cref="CharacterAnimationSetSO"/>。
    /// <para>
    /// 步幅速度直接取玩法配置（<c>HeroConfigSO</c> / <c>GuardConfigSO</c>）里的真实移速，
    /// 这样运行时"速度 ÷ 步幅"算出的播放倍数是自洽的，腿频和位移不会各走各的。
    /// </para>
    /// </summary>
    internal static class CharacterAnimationAssetBuilder
    {
        internal static void BuildAll()
        {
            EnsureFolder(CharacterModelCatalog.DataFolder);

            foreach (CharacterModelCatalog.ModelSpec spec in CharacterModelCatalog.Models)
            {
                BuildSet(spec);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[角色动画] 动画配置已生成到 {CharacterModelCatalog.DataFolder}（缺槽位会在上面逐条列出）。");
        }

        private static void BuildSet(CharacterModelCatalog.ModelSpec spec)
        {
            string fbxPath = CharacterModelCatalog.FbxPath(spec);
            List<AnimationClip> clips = LoadClips(fbxPath);

            if (clips.Count == 0)
            {
                Debug.LogError($"[角色动画] {fbxPath} 里没有动画片段，请确认 FBX 的 Import Animation 已勾选。");
                return;
            }

            AnimationClip idle = FindClip(clips, "idle");
            AnimationClip walk = FindClip(clips, "walk");
            AnimationClip sprint = FindClip(clips, "sprint");
            AnimationClip crouch = FindClip(clips, "crouch");
            AnimationClip attack = FindClip(clips, "attack-melee-right", "attack-melee-left");
            AnimationClip throwAttack = FindClip(clips, "holding-both-shoot", "attack-kick-right");
            AnimationClip ranged = FindClip(clips, "holding-right-shoot", "holding-left-shoot", "holding-both-shoot");
            AnimationClip carry = FindClip(clips, "holding-both", "holding-left");
            AnimationClip die = FindClip(clips, "die", "fall");

            string assetPath = CharacterModelCatalog.AssetPath(spec);
            CharacterAnimationSetSO set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSetSO>(assetPath);

            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CharacterAnimationSetSO>();
                AssetDatabase.CreateAsset(set, assetPath);
            }

            ResolveStrides(spec, out float walkStride, out float sprintStride, out float crouchStride);

            var serialized = new SerializedObject(set);
            serialized.FindProperty("_idle").objectReferenceValue = idle;
            serialized.FindProperty("_walk").objectReferenceValue = walk;
            serialized.FindProperty("_sprint").objectReferenceValue = sprint;
            serialized.FindProperty("_crouch").objectReferenceValue = crouch;
            serialized.FindProperty("_attack").objectReferenceValue = attack;
            serialized.FindProperty("_throwAttack").objectReferenceValue = throwAttack;
            serialized.FindProperty("_rangedAttack").objectReferenceValue = ranged;
            serialized.FindProperty("_carry").objectReferenceValue = carry;
            serialized.FindProperty("_die").objectReferenceValue = die;
            serialized.FindProperty("_walkStrideSpeed").floatValue = walkStride;
            serialized.FindProperty("_sprintStrideSpeed").floatValue = sprintStride;
            serialized.FindProperty("_crouchStrideSpeed").floatValue = crouchStride;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(set);
            ReportMissing(spec, idle, walk, sprint, crouch, attack, throwAttack, ranged, carry, die);
        }

        private static void ResolveStrides(CharacterModelCatalog.ModelSpec spec, out float walk, out float sprint, out float crouch)
        {
            if (spec.IsHero)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:HeroConfigSO"))
                {
                    var config = AssetDatabase.LoadAssetAtPath<HeroConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
                    if (config == null || config.Id != spec.Hero) continue;

                    walk = config.WalkSpeed;
                    sprint = config.SprintSpeed;
                    crouch = config.CrouchSpeed;
                    return;
                }
            }
            else
            {
                foreach (string guid in AssetDatabase.FindAssets("t:GuardConfigSO"))
                {
                    var config = AssetDatabase.LoadAssetAtPath<GuardConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
                    if (config == null) continue;

                    walk = config.MoveSpeed;
                    sprint = config.MoveSpeed * 1.6f;
                    crouch = config.MoveSpeed * 0.6f;
                    return;
                }
            }

            // 找不到配置时给一组保守默认值：0 会让播放倍数失效，动作变成死帧。
            walk = 1.5f;
            sprint = 3.6f;
            crouch = 0.9f;
        }

        private static void ReportMissing(
            CharacterModelCatalog.ModelSpec spec,
            AnimationClip idle, AnimationClip walk, AnimationClip sprint, AnimationClip crouch,
            AnimationClip attack, AnimationClip throwAttack, AnimationClip ranged,
            AnimationClip carry, AnimationClip die)
        {
            var missing = new List<string>();
            if (idle == null) missing.Add("idle");
            if (walk == null) missing.Add("walk");
            if (sprint == null) missing.Add("sprint");
            if (crouch == null) missing.Add("crouch");
            if (attack == null) missing.Add("attack");
            if (throwAttack == null) missing.Add("throw");
            if (ranged == null) missing.Add("ranged");
            if (carry == null) missing.Add("carry");
            if (die == null) missing.Add("die");

            if (missing.Count == 0)
            {
                Debug.Log($"[角色动画] {spec.Label} 九个槽位全部匹配成功。");
                return;
            }

            Debug.LogWarning($"[角色动画] {spec.Label} 缺少片段：{string.Join("、", missing)}（对应动作会静默不播）。");
        }

        private static List<AnimationClip> LoadClips(string fbxPath)
        {
            var result = new List<AnimationClip>();
            if (!File.Exists(fbxPath)) return result;

            foreach (Object asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) result.Add(clip);
            }

            return result;
        }

        /// <summary>按候选名依次匹配；Unity 可能给 clip 加上 "文件名|" 前缀，先剥掉再比。</summary>
        private static AnimationClip FindClip(List<AnimationClip> clips, params string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                foreach (AnimationClip clip in clips)
                {
                    if (string.Equals(BareName(clip.name), candidate, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return clip;
                    }
                }
            }

            return null;
        }

        private static string BareName(string clipName)
        {
            int bar = clipName.LastIndexOf('|');
            return (bar >= 0 ? clipName.Substring(bar + 1) : clipName).Trim();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
