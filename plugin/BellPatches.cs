using HarmonyLib;

namespace MSPokeball
{
    // O Monster Bell (item do jogo) ja faz voltar os monstros comuns derrotados da cena.
    // Aqui ele passa a fazer voltar tambem os campeoes ja derrotados da cena.
    [HarmonyPatch(typeof(MonsterBell), "ConfirmOpen")]
    public static class Patch_MonsterBell_ConfirmOpen
    {
        public static void Postfix()
        {
            ChampionRespawn.RespawnInScene();
        }
    }

    // Chefe revivido (Monster Bell): vencer ou capturar nao grava pontuacao/estrelas.
    [HarmonyPatch(typeof(ProgressManager), "ChampionKilled")]
    public static class Patch_ProgressManager_ChampionKilled
    {
        public static bool Prefix(Monster champion)
        {
            CombatController combat = CombatController.Instance;
            MonsterEncounter enc = combat != null ? combat.CurrentEncounter : null;
            if (enc == null || !ChampionRespawn.Revived.Contains(enc)) return true;
            return false;
        }
    }
}
