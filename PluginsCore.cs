using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using System;
using System.Reflection;

namespace AutoWorkout
{
    /// <summary>
    /// AutoWorkout（自动健身 QTE）—— SPT 5.0 (BepInEx 6 / Unity IL2CPP) 移植版。
    ///
    /// 原 4.1 逻辑不变：StartAction 重置点击状态，IsSuccessInput 记录玩家已点击，
    /// Finish 时若玩家没点击过且原判定失败，则强制成功。
    ///
    /// ══════════════ 与原版（4.1 / Mono）的差异 ══════════════
    ///   1. BaseUnityPlugin/Awake → BasePlugin/Load
    ///   2. harmony.PatchAll()（无参）→ 显式 PatchAll(typeof(...))，逐个 try/catch
    ///   3. 5.0 的 Finish 签名是 Finish(bool success, CancellationToken)，
    ///      用位置占位符 __0 绑定并改写 success —— 不依赖参数名是否保留
    ///   4. StartAction / IsSuccessInput 在 5.0 interop 里仍是 public 方法
    /// </summary>
    [BepInPlugin(PluginsInfo.GUID, PluginsInfo.NAME, PluginsInfo.VERSION)]
    [BepInProcess("EscapeFromTarkov.exe")]
    public class PluginsCore : BasePlugin
    {
        public override void Load()
        {
            Log.LogInfo("AutoWorkout 5.0 正在加载...");

            var harmony = new Harmony(PluginsInfo.GUID);
            var patchTypes = new[]
            {
                typeof(QTEResetPatch),
                typeof(QTEClickTrackerPatch),
                typeof(AutoGymTimeoutPatch),
            };

            int ok = 0, fail = 0;
            foreach (var type in patchTypes)
            {
                try
                {
                    harmony.PatchAll(type);
                    ok++;
                    Log.LogInfo($"[AutoWorkout] 补丁已挂载: {type.Name}");
                }
                catch (Exception ex)
                {
                    fail++;
                    Log.LogError($"[AutoWorkout] 补丁挂载失败 {type.Name}: {ex}");
                }
            }

            Log.LogInfo($"[AutoWorkout] 补丁统计: 成功 {ok}, 失败 {fail}");
        }
    }

    public static class QTEStateManager
    {
        public static bool HasPlayerClicked = false;
    }

    [HarmonyPatch]
    internal static class QTEResetPatch
    {
        private static MethodBase TargetMethod()
        {
            var m = AccessTools.Method(typeof(EFT.Hideout.ShrinkingCircleQTE), "StartAction");
            if (m == null) throw new MissingMethodException("ShrinkingCircleQTE.StartAction 未找到");
            return m;
        }

        [HarmonyPrefix]
        private static void Prefix()
        {
            QTEStateManager.HasPlayerClicked = false;
        }
    }

    [HarmonyPatch]
    internal static class QTEClickTrackerPatch
    {
        private static MethodBase TargetMethod()
        {
            var m = AccessTools.Method(typeof(EFT.Hideout.ShrinkingCircleQTE), "IsSuccessInput");
            if (m == null) throw new MissingMethodException("ShrinkingCircleQTE.IsSuccessInput 未找到");
            return m;
        }

        [HarmonyPrefix]
        private static void Prefix()
        {
            QTEStateManager.HasPlayerClicked = true;
        }
    }

    [HarmonyPatch]
    internal static class AutoGymTimeoutPatch
    {
        private static MethodBase TargetMethod()
        {
            var m = AccessTools.Method(typeof(EFT.Hideout.ShrinkingCircleQTE), "Finish");
            if (m == null) throw new MissingMethodException("ShrinkingCircleQTE.Finish 未找到");
            return m;
        }

        [HarmonyPrefix]
        private static void Prefix(ref bool __0)
        {
            if (!__0 && !QTEStateManager.HasPlayerClicked)
            {
                __0 = true;
            }
        }
    }
}
