using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MSPokeball
{
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        public static Plugin Instance { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            _harmony = new Harmony(PluginInfo.Guid);
            _harmony.PatchAll();

            try
            {
                DiagPatches.ApplyManualPatches(_harmony);
            }
            catch (System.Exception e)
            {
                Log.LogError("Falha ao aplicar patches de diagnostico: " + e);
            }

            try
            {
                CapturePatches.ApplyPatches(_harmony);
            }
            catch (System.Exception e)
            {
                Log.LogError("Falha ao aplicar patches de captura: " + e);
            }

            Log.LogInfo(PluginInfo.Name + " v" + PluginInfo.Version + " carregado.");
        }

        private void Update()
        {
            PokeballItem.EnsureRegistered();
            PokeballIcon.ApplyAll();
            BoxRewards.Apply();
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
            Instance = null;
        }
    }

    public static class PluginInfo
    {
        public const string Guid = "com.lau.mspokeball";
        public const string Name = "MSPokeball";
        public const string Version = "0.1.0";
    }
}
