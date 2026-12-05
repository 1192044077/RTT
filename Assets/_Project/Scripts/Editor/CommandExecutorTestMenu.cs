using RTT.Core;
using RTT.Gameplay.Commands;
using RTT.Gameplay.Units;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// CommandExecutor 的测试面板（仅编辑器）。
    /// 用一个只存在于编辑器程序集的假指令，验证「被替换时 Cancel」「跑完也清理」两条路径，
    /// 不污染运行时代码，也不进入打包体。
    /// </summary>
    [CustomEditor(typeof(CommandExecutor))]
    public sealed class CommandExecutorTestMenu : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("进入 Play 模式后，可用下方按钮下达测试指令。", MessageType.Info);
                return;
            }

            var executor = (CommandExecutor)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("测试指令", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("1 秒（成功）")) Issue(executor, 1f, true);
                if (GUILayout.Button("5 秒（用于验证被替换）")) Issue(executor, 5f, true);
                if (GUILayout.Button("1 秒（失败）")) Issue(executor, 1f, false);
            }

            if (GUILayout.Button("立即取消当前指令")) executor.CancelCurrentCommand();

            EditorGUILayout.LabelField("当前指令", executor.CurrentCommand == null ? "（空）" : executor.CurrentCommand.GetType().Name);
            EditorGUILayout.LabelField("状态", executor.Status.ToString());
            EditorGUILayout.HelpBox("状态每帧变化不会自动刷新，点一下 Inspector 空白处即可重新读取。", MessageType.None);
        }

        private static void Issue(CommandExecutor executor, float duration, bool succeed)
        {
            HeroUnit hero = executor.Hero;
            if (hero == null)
            {
                Debug.LogWarning("[CommandExecutorTest] 执行器上没有 HeroUnit，无法下达测试指令。");
                return;
            }

            executor.TryIssue(new TestCommand(hero, duration, succeed));
        }
    }

    /// <summary>
    /// 仅存在于 Assembly-CSharp-Editor 的假指令：不做任何实际行为，只按计时器返回终态，
    /// 并在 Execute / Tick 终态 / Cancel 三处打日志，便于核对执行器的清理是否成对。
    /// </summary>
    internal sealed class TestCommand : ICommand
    {
        private readonly HeroUnit _hero;
        private readonly float _duration;
        private readonly bool _succeed;
        private float _elapsed;
        private bool _cancelled;

        public TestCommand(HeroUnit hero, float duration, bool succeed)
        {
            _hero = hero;
            _duration = duration;
            _succeed = succeed;
        }

        public HeroId Hero => _hero.Id;

        public CommandPreviewData Preview =>
            new CommandPreviewData(_hero.transform.position, _hero.transform.position);

        public bool CanExecute() => true;

        public void Execute()
        {
            Debug.Log($"[TestCommand] Execute：持续 {_duration:F1}s，预期终态 {(_succeed ? "Succeeded" : "Failed")}");
        }

        public CommandStatus Tick(float deltaTime)
        {
            _elapsed += deltaTime;
            if (_elapsed < _duration) return CommandStatus.Running;

            Debug.Log($"[TestCommand] Tick 到达终态：{(_succeed ? "Succeeded" : "Failed")}（{_elapsed:F1}s）");
            return _succeed ? CommandStatus.Succeeded : CommandStatus.Failed;
        }

        public void Cancel()
        {
            // 幂等：执行器在终态与替换两条路径都会调用它。
            if (_cancelled) return;
            _cancelled = true;

            Debug.Log("[TestCommand] Cancel()：清理完成。若此行出现在 Tick 终态之后，说明执行器对成功/失败也做了统一清理。");
        }
    }
}
