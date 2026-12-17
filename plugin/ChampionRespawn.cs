using UnityEngine;

namespace MSPokeball
{
    // Faz os campeoes ja derrotados DESTA cena voltarem a lutar (usado pelo Monster Bell).
    // Nao mexe no save: o jogo so desativa o objeto do campeao quando a cena carrega.
    public static class ChampionRespawn
    {
        // Lutas revividas: nao podem mexer em pontuacao/estrelas/rank (ver patch abaixo).
        public static readonly System.Collections.Generic.HashSet<MonsterEncounter> Revived =
            new System.Collections.Generic.HashSet<MonsterEncounter>();

        public static void RespawnInScene()
        {
            if (GameController.Instance == null)
            {
                return;
            }
            MonsterEncounter[] all = Resources.FindObjectsOfTypeAll<MonsterEncounter>();
            foreach (MonsterEncounter enc in all)
            {
                if (enc == null || enc.EncounterType != EEncounterType.Champion || enc.DarkCatzerker)
                {
                    continue;
                }
                // ignora prefabs/assets (so objetos de uma cena carregada)
                if (!enc.gameObject.scene.IsValid() || !enc.gameObject.scene.isLoaded)
                {
                    continue;
                }
                // so os ja derrotados: ou o jogo desativou o objeto ao carregar a cena, ou ele foi
                // derrotado agora e continua ativo mas marcado como completo.
                bool inactive = !enc.gameObject.activeSelf;
                if (!inactive && !enc.IsCompleted)
                {
                    continue;
                }

                if (inactive)
                {
                    enc.gameObject.SetActive(true);
                    if (!enc.gameObject.activeInHierarchy)
                    {
                        Plugin.Log.LogWarning("[campeao] " + enc.name + " continua inativo (um objeto pai esta desativado por script).");
                        continue;
                    }
                }

                enc.IsCompleted = false;
                enc.DeterminedEnemies = null;
                enc.SpawnEnemies();
                Revived.Add(enc);

                // Efeito de surgir (aparece aos poucos), parecido com o da horda que volta.
                if (enc.DeterminedEnemies != null)
                {
                    foreach (Monster spawned in enc.DeterminedEnemies)
                    {
                        if (spawned != null)
                        {
                            ColorTween.StartTween(spawned.gameObject, GameDefines.WhiteZeroA, GameDefines.Gray, 0.6f);
                        }
                    }
                }
            }
        }
    }
}
