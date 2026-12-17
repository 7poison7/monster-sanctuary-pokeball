using System;
using HarmonyLib;

namespace MSPokeball
{
    // Registra no log excecoes em StartAction (sem isso a Unity as engole e o combate trava calado).
    public static class DiagPatches
    {
        public static void ApplyManualPatches(Harmony harmony)
        {
            Type[] args = { typeof(BaseAction), typeof(ITargetable), typeof(ITargetable) };
            harmony.Patch(AccessTools.Method(typeof(CombatController), "StartAction", args),
                finalizer: new HarmonyMethod(typeof(Patch_CombatController_StartAction_Finalizer), "Finalizer"));
            harmony.Patch(AccessTools.Method(typeof(Monster), "StartAction", args),
                finalizer: new HarmonyMethod(typeof(Patch_Monster_StartAction_Finalizer), "Finalizer"));
        }
    }

    // Finalizer: roda SEMPRE, mesmo se o metodo original lancar excecao (diferente de prefix/postfix,
    // que nao rodam se o original explodir antes de terminar). __exception vem preenchido se houve
    // excecao; devolvemos ela sem mudar nada (so pra logar - nao queremos mascarar o erro real).
    public static class Patch_CombatController_StartAction_Finalizer
    {
        public static Exception Finalizer(BaseAction action, ITargetable target, ITargetable originalTarget, Exception __exception)
        {
            if (__exception != null)
            {
                Plugin.Log.LogError("[diag] 0c-EXC) EXCECAO dentro de CombatController.StartAction. acao="
                    + (action != null ? action.name : "null") + " ehPokebola="
                    + (action != null && action.GetComponent<ActionCapture>() != null)
                    + "\n" + __exception);
            }
            return __exception;
        }
    }

    public static class Patch_Monster_StartAction_Finalizer
    {
        public static Exception Finalizer(Monster __instance, BaseAction action, ITargetable target, ITargetable originalTarget, Exception __exception)
        {
            if (__exception != null)
            {
                Plugin.Log.LogError("[diag] 1-EXC) EXCECAO dentro de Monster.StartAction. caster="
                    + (__instance != null ? __instance.OriginalMonsterName : "null")
                    + "\n" + __exception);
            }
            return __exception;
        }
    }
}
