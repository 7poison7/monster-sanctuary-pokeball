using System.Collections.Generic;
using UnityEngine;

namespace MSPokeball
{
    // Copia as habilidades do inimigo capturado (src, o clone de combate) para o monstro novo do jogador
    // (dst, criado por AddMonsterByPrefab). O inimigo selvagem recebe as habilidades por LearnAISkills
    // (lista Actions/Passives), sem usar a arvore de habilidades; o monstro do jogador so guarda o que
    // esta marcado como Learned na arvore (o save grava Actions + passivas da arvore). Por isso cada
    // habilidade e procurada na arvore do dst (por ID) e aprendida do jeito do jogo: SkillManager.LearnSkill(entry),
    // na ordem da cadeia de ParentAction (raiz -> final), gastando os pontos de habilidade.
    // Habilidades que so existem no AI (fora da arvore) nao sobrevivem ao salvar: sao puladas e vao pro log.
    public static class SkillTransfer
    {
        private class Found
        {
            public SkillTree Tree;
            public SkillTreeEntry Entry;
            public int Tier;
        }

        public static void Copy(Monster src, Monster dst)
        {
            SkillManager from = src.SkillManager;
            SkillManager to = dst.SkillManager;
            int pointsBefore = to.SkillPoints;
            int learned = 0;
            var skipped = new List<string>();

            // Acoes: ParentActions do src sao as versoes antigas ja substituidas; a cadeia cobre elas.
            var actions = new List<BaseAction>(from.Actions);
            foreach (BaseAction action in actions)
            {
                if (action == null) continue;

                if (action.Ultimate)
                {
                    if (dst.Level >= 40 && !to.Actions.Contains(action) && ContainsGO(to.Ultimates, action.gameObject))
                    {
                        to.LearnSkill(action.gameObject);
                        learned++;
                    }
                    else if (!to.Actions.Contains(action)) skipped.Add("ultimate " + SafeName(action));
                    continue;
                }

                // cadeia raiz -> folha
                // O selvagem NAO aprende as versoes 2, 3...: a IA usa SkillManager.GetHighestUsableSkill, que
                // sobe a arvore ate a versao mais alta liberada pelo nivel (e pela mana, que aqui ignoramos).
                // Entao a habilidade "de verdade" dele e a mais alta da cadeia que o nivel permite.
                BaseAction top = HighestUsable(to, action, dst.Level, 0);
                var chain = new List<BaseAction>();
                for (BaseAction a = top; a != null; a = a.ParentAction) chain.Insert(0, a);

                foreach (BaseAction step in chain)
                {
                    if (HasAction(to, step)) continue;
                    Found f = Find(to, step);
                    if (f == null)
                    {
                        if (step == top) skipped.Add(SafeName(step) + " (fora da arvore)");
                        continue;
                    }
                    if (f.Entry.Learned) continue;
                    if (dst.Level < (f.Tier - 1) * 10)
                    {
                        skipped.Add(SafeName(step) + " (nivel baixo pro tier " + (f.Tier + 1) + ")");
                        continue;
                    }
                    to.LearnSkill(f.Entry);
                    learned++;
                }
            }

            // Passivas: so as que o src tem e o dst ainda nao.
            var passives = new List<PassiveSkill>(from.Passives);
            foreach (PassiveSkill passive in passives)
            {
                if (passive == null) continue;
                if (HasPassive(to, passive)) continue;
                if (from.GetLightPassive() == passive || from.GetDarkPassive() == passive || from.GetShiftPassive() == passive) continue;
                Found f = Find(to, passive);
                if (f == null) { skipped.Add(SafeName(passive) + " (passiva fora da arvore)"); continue; }
                if (dst.Level < (f.Tier - 1) * 10) { skipped.Add(SafeName(passive) + " (nivel baixo)"); continue; }
                to.LearnSkill(f.Entry);
                learned++;
            }

            // LearnSkill(entry) ja desconta 1 ponto por habilidade; nunca deixar negativo.
            if (to.SkillPoints < 0) to.SkillPoints = 0;
            // LearnSkill(entry) marca LearnedRecently, o que deixa o jogador desfazer o ponto na tela de
            // habilidades. As habilidades herdadas do selvagem nao podem ser realocadas.
            to.ClearRecentlyLearnedSkills();
            dst.CalculateCurrentStats();

            var srcNames = new List<string>();
            foreach (BaseAction a in from.Actions) srcNames.Add(SafeName(a));
            foreach (BaseAction a in from.ParentActions) srcNames.Add("pai:" + SafeName(a));
            foreach (PassiveSkill p in from.Passives) srcNames.Add("passiva:" + SafeName(p));
            Plugin.Log.LogInfo("[capture] habilidades do selvagem: " + string.Join(", ", srcNames.ToArray()));

            Plugin.Log.LogInfo("[capture] habilidades copiadas: " + learned + " (pontos " + pointsBefore + " -> " + to.SkillPoints + ")"
                + (skipped.Count > 0 ? " | puladas: " + string.Join(", ", skipped.ToArray()) : ""));
        }

        // Mesma regra de SkillManager.GetHighestUsableSkill (portas por nivel), sem checar mana.
        private static BaseAction HighestUsable(SkillManager sm, BaseAction action, int level, int depth)
        {
            if (depth > 10) return action;
            foreach (SkillTree tree in sm.SkillTrees)
            {
                for (int tier = 0; tier < SkillTree.TierCount; tier++)
                {
                    if ((tier - 1) * 10 > level || (tier != 0 && level <= 3)) continue;
                    foreach (SkillTreeEntry entry in tree.GetSkillsByTier(tier))
                    {
                        BaseAction child = entry.Skill as BaseAction;
                        if (child != null && child.ParentAction == action) return HighestUsable(sm, child, level, depth + 1);
                    }
                }
            }
            return action;
        }

        private static Found Find(SkillManager sm, BaseSkill skill)
        {
            foreach (SkillTree tree in sm.SkillTrees)
            {
                for (int tier = 0; tier < SkillTree.TierCount; tier++)
                {
                    foreach (SkillTreeEntry entry in tree.GetSkillsByTier(tier))
                    {
                        if (entry.Skill != null && entry.Skill.ID == skill.ID && !entry.Learned)
                            return new Found { Tree = tree, Entry = entry, Tier = tier };
                    }
                }
            }
            return null;
        }

        private static bool HasAction(SkillManager sm, BaseAction a)
        {
            foreach (BaseAction x in sm.Actions) if (x != null && x.ID == a.ID) return true;
            foreach (BaseAction x in sm.ParentActions) if (x != null && x.ID == a.ID) return true;
            return false;
        }

        private static bool HasPassive(SkillManager sm, PassiveSkill p)
        {
            foreach (PassiveSkill x in sm.Passives) if (x != null && x.ID == p.ID) return true;
            return false;
        }

        private static bool ContainsGO(List<GameObject> list, GameObject go)
        {
            foreach (GameObject g in list) if (g != null && g.GetComponent<BaseSkill>() != null && go.GetComponent<BaseSkill>() != null
                && g.GetComponent<BaseSkill>().ID == go.GetComponent<BaseSkill>().ID) return true;
            return false;
        }

        private static string SafeName(BaseSkill s)
        {
            try { return s.GetName() + "#" + s.ID; } catch { return s.name + "#" + s.ID; }
        }
    }
}
