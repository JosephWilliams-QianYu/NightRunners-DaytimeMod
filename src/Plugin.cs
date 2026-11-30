using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Ronin.Day
{
    /// <summary>
    /// Night Runners 白天模式 / Daytime mode.
    ///
    /// The game's own sky (AzureSky) is pinned to night art direction and its clock can not
    /// drive it, so this mod builds the daytime look itself: a real sun light created at
    /// runtime (the same trick the rain mod uses for lightning), a camera-following dome with
    /// a runtime sky gradient, a second dome with procedural clouds, plus ambient / fog /
    /// reflection and car-probe tuning. Nothing in the game files is modified.
    /// </summary>
    [BepInPlugin(Guid, "Night Runners 白天模式", Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "chenqianyu.nrday";
        public const string Version = "1.2.0";

        internal static ManualLogSource L = null!;

        internal static ConfigEntry<string> Preset = null!;
        internal static ConfigEntry<float> FogDensity = null!;
        internal static ConfigEntry<float> AmbientIntensity = null!;
        internal static ConfigEntry<float> CarReflection = null!;

        public override void Load()
        {
            L = Log;

            Preset = Config.Bind("Day", "Preset", "Cloudy",
                new ConfigDescription(
                    "启动预设：Overcast = 阴天，Clear = 晴朗，Cloudy = 多云。游戏内可在面板第一行切换。",
                    new AcceptableValueList<string>("Overcast", "Clear", "Cloudy")));
            FogDensity = Config.Bind("Day", "FogDensity", 0.00200f,
                new ConfigDescription("雾密度（指数平方），0–0.004。", new AcceptableValueRange<float>(0f, 0.004f)));
            AmbientIntensity = Config.Bind("Day", "AmbientIntensity", 2.50f,
                new ConfigDescription("环境光强度，0–3（烘焙夜景主要靠它抬亮）。", new AcceptableValueRange<float>(0f, 3f)));
            CarReflection = Config.Bind("Day", "CarReflection", 0.45f,
                new ConfigDescription("车身反射探针强度，0–1.5（过高会过曝）。", new AcceptableValueRange<float>(0f, 1.5f)));

            switch ((Preset.Value ?? string.Empty).ToLowerInvariant())
            {
                case "clear": DayScene.Preset = DayScene.SkyPreset.Clear; break;
                case "overcast": DayScene.Preset = DayScene.SkyPreset.Overcast; break;
                default: DayScene.Preset = DayScene.SkyPreset.Cloudy; break;
            }

            DayScene.ApplyPresetValues();
            DayScene.FogDensity = FogDensity.Value;
            DayScene.AmbientIntensity = AmbientIntensity.Value;
            DayScene.CarReflBright = CarReflection.Value;

            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<DayBehaviour>();
                var go = new GameObject("NRDayBehaviour");
                go.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<DayBehaviour>();

                Harmony.CreateAndPatchAll(typeof(TickPatch));

                L.LogInfo("day mode ready " + Version + " | F3 toggle, F4 sun angle, O panel, preset=" + Preset.Value);
            }
            catch (Exception e)
            {
                L.LogError("day mode failed to start: " + e);
            }
        }
    }

    /// <summary>Drives DayScene after the game has run its own per-frame sky pass.</summary>
    [HarmonyPatch(typeof(GodConstant), "Update")]
    internal static class TickPatch
    {
        private static void Postfix()
        {
            DayScene.Tick();
        }
    }

    internal sealed class DayBehaviour : MonoBehaviour
    {
        public DayBehaviour(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.F3))
                {
                    DayScene.Toggle();
                    Plugin.L.LogInfo("[day] toggled -> " + DayScene.On);
                    return;
                }
                if (Input.GetKeyDown(KeyCode.F4))
                {
                    DayScene.CycleSun();
                    return;
                }
                DayScene.HandleKeys();
            }
            catch (Exception e)
            {
                Plugin.L.LogWarning("[day] update: " + e.Message);
            }
        }

        private void OnGUI()
        {
            try { DayScene.DrawGui(); } catch { }
        }
    }
}
