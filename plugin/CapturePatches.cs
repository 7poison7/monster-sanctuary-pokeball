using HarmonyLib;
using UnityEngine;

namespace MSPokeball
{
    // Patches de GAMEPLAY (diferente de DiagPatches, que e so diagnostico): aqui e onde o monstro
    // capturado (guardado em CaptureManager.PendingThisBattle) realmente vira parte do time do jogador.
    //
    // Ponto de gancho: CombatController.OnEndCombatFinished(), chamado quando a tela de resultado/vitoria
    // fecha. Ali o jogo PERCORRE Enemies/DeadEnemies/BackupEnemies e da Destroy() no GameObject de cada
    // um (decompilado confirma isso, incluindo os que morreram - "DeadEnemies"). Por isso o patch tem que
    // rodar como PREFIX (antes do metodo original), senao o GameObject do monstro capturado ja foi
    // destruido quando a gente for mexer nele.
    public static class CapturePatches
    {
        public static void ApplyPatches(Harmony harmony)
        {
            var original = AccessTools.Method(typeof(CombatController), "OnEndCombatFinished");
            if (original == null)
            {
                Plugin.Log.LogError("[capture] NAO achei CombatController.OnEndCombatFinished pra patchear.");
                return;
            }
            try
            {
                harmony.Patch(original, prefix: new HarmonyMethod(typeof(Patch_OnEndCombatFinished).GetMethod(nameof(Patch_OnEndCombatFinished.Prefix))));
                Plugin.Log.LogInfo("[capture] patch aplicado em CombatController.OnEndCombatFinished (prefix)");
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError("[capture] FALHOU o patch em OnEndCombatFinished: " + e);
            }
        }
    }

    public static class Patch_OnEndCombatFinished
    {
        public static void Prefix(CombatController __instance)
        {
            if (CaptureManager.PendingThisBattle.Count == 0) return;

            foreach (Monster captured in CaptureManager.PendingThisBattle)
            {
                if (captured == null)
                {
                    Plugin.Log.LogWarning("[capture] um monstro pendente de captura estava null na hora de mover pra reserva (ja foi destruido?).");
                    continue;
                }

                int level = captured.Level;
                EShift shift = captured.Shift;
                int speciesId = captured.ID;
                string debugName = captured.OriginalMonsterName;

                // Tira das listas de combate ANTES do original rodar, senao o Destroy() pega ele junto.
                __instance.Enemies?.Remove(captured);
                __instance.DeadEnemies?.Remove(captured);
                __instance.BackupEnemies?.Remove(captured);
                if (GameController.Instance != null && GameController.Instance.EnemiesSpawned != null)
                {
                    GameController.Instance.EnemiesSpawned.Remove(captured);
                }

                // Limpa a healthbar de combate - HealthBar.Cleanup() desativa a barra e zera as
                // referencias cruzadas. Sem isso ela fica orfa e visivel pra sempre (o loop original so
                // limpa quem ainda esta em Enemies, e a gente ja tirou o monstro de la).
                captured.HealthBar?.Cleanup();

                // NAO da pra so "promover" o GameObject de combate do inimigo a monstro de jogador: ele
                // foi montado pra ser um inimigo (SkillManager.BaseSkills vazio -> sem ataque nenhum,
                // SkillPoints default de 12 do Awake() nunca corrigido pelo nivel real, stats calculados
                // com formula de inimigo, etc). O caminho seguro e usar o MESMO metodo oficial que o jogo
                // usa pra chocar ovo / carregar save (MonsterManager.AddMonsterByPrefab), que faz toda a
                // inicializacao de verdade (stats, skills iniciais, arma padrao, etc) - e so descartar o
                // clone de combate depois.
                GameObject speciesPrefab = GameController.Instance?.WorldData?.GetReferenceable<Monster>(speciesId)?.gameObject;
                if (speciesPrefab == null)
                {
                    Plugin.Log.LogError("[capture] NAO achei o prefab oficial da especie ID=" + speciesId
                        + " (" + debugName + "). Capturado NAO foi adicionado ao time - clone de combate sera so descartado.");
                }
                else
                {
                    Monster newMonster = PlayerController.Instance.Monsters.AddMonsterByPrefab(speciesPrefab, shift);
                    newMonster.SetLevel(level);
                    // Herda as habilidades que o selvagem tinha (ataques e passivas), gastando pontos.
                    try { SkillTransfer.Copy(captured, newMonster); }
                    catch (System.Exception e) { Plugin.Log.LogError("[capture] falha copiando habilidades: " + e); }
                    newMonster.CalculateCurrentStats();
                    newMonster.Recover();

                    Plugin.Log.LogInfo("[capture] " + newMonster.OriginalMonsterName + " nivel " + newMonster.Level
                        + " adicionado como monstro de jogador de verdade (via AddMonsterByPrefab). Reserva agora com "
                        + PlayerController.Instance.Monsters.Inactive.Count + " monstro(s).");
                }

                // O clone de combate ja nao esta em nenhuma lista do CombatController/GameController,
                // entao o Destroy() em lote do metodo original nao vai pegar ele - temos que descartar
                // explicitamente pra nao vazar um GameObject orfao na cena.
                Object.Destroy(captured.gameObject);
            }

            // O jogo limpa as barras de vida so ate Min(3, Enemies.Count). Como o capturado saiu de Enemies,
            // sobrava uma barra visivel (derrota com inimigos ainda vivos). Limpa todas aqui.
            if (__instance.EnemyHealthBars != null)
            {
                foreach (HealthBar bar in __instance.EnemyHealthBars) bar?.Cleanup();
            }
            __instance.ChampionHealthBar?.Cleanup();

            CaptureManager.ClearAfterBattle();
        }
    }
}
