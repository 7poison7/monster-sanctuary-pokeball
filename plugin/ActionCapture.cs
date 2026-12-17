using UnityEngine;
using System.Collections;

namespace MSPokeball
{
    // Modifier anexado ao mesmo GameObject do BaseAction da pokebola (igual ActionDamage/ActionHeal fazem
    // com ataques e pocoes). StartAction() roda assim que o jogador confirma o alvo; a captura de verdade
    // (zerar vida + registrar) so acontece no final da animacao visual (CaptureAnimation), em caso de sucesso.
    public class ActionCapture : ActionModifier
    {
        public bool LastResultSuccess { get; private set; }
        public bool LastResultResolved { get; private set; }

        // posicao em PokeballItem.Balls; publico para ser copiado quando o jogo clona a acao
        public int BallIndex;

        public override void StartAction()
        {
            try
            {
                // Roda no Plugin.Instance (persiste a partida inteira) em vez de "this" - o GameObject
                // da acao/item e destruido/desativado logo apos o uso, o que mataria a Coroutine no meio
                // da animacao sem nenhum erro (bug confirmado em jogo: a captura calculava mas a
                // animacao nunca rodava nenhum frame, combate ja seguia pro proximo turno na hora).
                // O combate so passa a vez quando Timer >= Duration (BaseAction.Update). Segura a acao
                // ate a animacao acabar; o teto evita travar o combate se a Coroutine der erro.
                Action.Duration = MAX_ACTION_SECONDS;
                Plugin.Instance.StartCoroutine(HoldActionUntilDone(Action));
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError("ActionCapture deu erro: " + e);
            }
        }

        private const float MAX_ACTION_SECONDS = 15f;

        // Conta como derrotado (vitoria, exp e loot) sem a animacao de morte: faz os efeitos de
        // MonsterStateManager.StartDying e vai direto pro estado Dead. Como IsDead() ja fica true,
        // o CheckDeath() do fim da acao nao chama StartDying.
        private static void RemoveWithoutDeathAnimation(Monster target)
        {
            target.ModifyHealth(-target.CurrentHealth);
            target.HealthBar?.Hide();
            target.StateManager.State.SetState(MonsterStateManager.States.Dead);
            CombatController.Instance.UpkeepManager.RemoveTriggersOfMonster(target);
            ChampionVisual championVisual = target.GetComponent<ChampionVisual>();
            if (championVisual != null) championVisual.StartDying();
            foreach (Monster opposite in CombatController.Instance.GetOppositeMonsters(target))
            {
                if (!opposite.IsDead()) opposite.SkillManager.OnEnemyDeath(target);
            }
            target.ClearRedirects();
        }

        private IEnumerator HoldActionUntilDone(BaseAction runningAction)
        {
            yield return Plugin.Instance.StartCoroutine(ResolveCaptureRoutine());
            // libera no proximo Update: ai o jogo checa a morte do alvo e passa a vez
            if (runningAction != null) runningAction.Duration = runningAction.Timer;
        }

        private IEnumerator ResolveCaptureRoutine()
        {
            LastResultResolved = false;
            Monster target = Action.Target as Monster;
            if (target == null)
            {
                Plugin.Log.LogWarning("ActionCapture: alvo nao e um Monster unico (SingleEnemy esperado).");
                yield break;
            }

            Monster caster = Action.Caster;
            if (caster == null)
            {
                Plugin.Log.LogWarning("ActionCapture: caster nulo.");
                yield break;
            }

            float hpPercent = target.MaxHealth > 0 ? (float)target.CurrentHealth / target.MaxHealth : 0f;

            int journalIndex = GameController.Instance != null ? GameController.Instance.GetMonsterJournalIndex(target) : -1;
            int totalInJournal = GameController.Instance != null && GameController.Instance.MonsterJournalList != null
                ? GameController.Instance.MonsterJournalList.Count : 0;
            int band = 4; // nao achado no bestiario: trata como o mais raro (mais dificil), e o padrao mais seguro
            if (journalIndex >= 0 && totalInJournal > 0)
            {
                band = Mathf.Clamp((journalIndex * 5) / totalInJournal, 0, 4);
            }

            float totalBuff = target.BuffManager != null ? target.BuffManager.GetTotalBuffStrength() : 0f;
            float totalDebuff = target.BuffManager != null ? target.BuffManager.GetTotalDebuffStrength() : 0f;
            // Stacks negativos (Bleed, Wound, Blind, Tether etc.: SpecialBuff com IsNegative) tambem
            // valem como debuff, com a mesma conta dos debuffs nativos (1 + 0,5 por stack extra).
            // Stacks positivos (Age, Charge, PowerFocus, Predation, Redirect) valem como buff e
            // dificultam a captura. Champion e Infinity ficam de fora (marcas fixas do tipo de luta);
            // Resistance/Weakness elementais nao tem stacks.
            float negativeStacks = 0f;
            float positiveStacks = 0f;
            if (target.BuffManager != null && target.BuffManager.SpecialBuffs != null)
            {
                foreach (SpecialBuff special in target.BuffManager.SpecialBuffs)
                {
                    if (special == null || special.Stacks <= 0) continue;
                    float strength = 1f + (special.Stacks - 1) * 0.5f;
                    if (special.IsNegative)
                    {
                        negativeStacks += strength;
                        continue;
                    }
                    switch (special.BuffType)
                    {
                        case BuffManager.ESpecialBuff.Age:
                        case BuffManager.ESpecialBuff.Charge:
                        case BuffManager.ESpecialBuff.PowerFocus:
                        case BuffManager.ESpecialBuff.Predation:
                        case BuffManager.ESpecialBuff.Redirect:
                            positiveStacks += strength;
                            break;
                    }
                }
            }
            totalDebuff += negativeStacks;
            totalBuff += positiveStacks;
            float shieldPercent = target.MaxHealth > 0 ? (float)target.Shield / target.MaxHealth : 0f;
            bool isChampion = target.IsChampion;
            bool isUniqueChampion = isChampion && UniqueChampions.IsUnique(target);

            BallType ball = PokeballItem.Balls[BallIndex];
            float chance = ball.Guaranteed
                ? 1f
                : CaptureFormula.Calculate(hpPercent, band, totalBuff, totalDebuff, isChampion, isUniqueChampion, ball.Multiplier, shieldPercent);
            Plugin.Log.LogInfo("Bola usada: " + ball.Name);

            Plugin.Log.LogInfo(string.Format(
                "Pokebola em {0}: hp%={1:0.00} faixaRaridade={2} buff={3:0.00} (stacksPos={10:0.00}) debuff={4:0.00} (stacksNeg={9:0.00}) chefe={5} chefeUnico={6} escudo={8:0.00} chance={7:0.00} semLimite={11:0.0000}",
                target.OriginalMonsterName, hpPercent, band, totalBuff, totalDebuff, isChampion, isUniqueChampion, chance, shieldPercent, negativeStacks, positiveStacks, ball.Guaranteed ? 1f : CaptureFormula.LastRaw));

            yield return Plugin.Instance.StartCoroutine(CaptureAnimation.PlayCaptureAnimation(
                this,
                caster,
                target,
                chance,
                ball.SpriteX,
                (bool success) =>
                {
                    LastResultSuccess = success;
                    LastResultResolved = true;

                    if (success)
                    {
                        CaptureManager.RegisterCapture(target);
                        RemoveWithoutDeathAnimation(target);
                        Plugin.Log.LogInfo(string.Format("[ActionCapture] CAPTUROU: {0} - removido do combate e registrado.", target.OriginalMonsterName));
                    }
                    else
                    {
                        Plugin.Log.LogInfo(string.Format("[ActionCapture] FALHOU: {0} - animacao de falha concluida.", target.OriginalMonsterName));
                    }
                }
            ));
        }
    }
}
