using System.Collections.Generic;

namespace MSPokeball
{
    // Chefes (Campeoes) cuja especie NAO aparece como monstro selvagem em lugar nenhum do jogo.
    // Eles ganham dificuldade extra de captura (x0,6 alem do x0,35 de chefe).
    // Fonte: guia NG+ da comunidade (Steam, Kuriki, atualizado nov/2023), que marca em negrito os campeoes
    // sem encontro selvagem. Ficam FORA da lista (existem tambem como selvagem): Steam Golem, Monk,
    // Minitaur, Specter, Beetloid, Raduga e Qilin.
    // O nome comparado e Monster.OriginalMonsterName (chave de traducao = nome em ingles). A comparacao
    // ignora maiusculas, espacos e apostrofos.
    public static class UniqueChampions
    {
        private static readonly HashSet<string> Names = Build(
            "Goblin King",
            "Akhlut",
            "Kanko",
            "Elderjel",
            "Asura",
            "Goblin Pilot",
            "Dracozul",
            "Brutus",
            "Draconoir",
            "Spinner",
            "King Blob",
            "Vodinoy",
            "Aazerach",
            "Diavola",
            "Gryphonix",
            "Vertraag",
            "Mad Lord",
            "Ascendant",
            "Dracomer",
            "Terradrile"
        );

        private static HashSet<string> Build(params string[] names)
        {
            var set = new HashSet<string>();
            foreach (string n in names)
            {
                set.Add(Normalize(n));
            }
            return set;
        }

        private static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }
            return name.Replace(" ", "").Replace("'", "").ToLowerInvariant();
        }

        public static bool IsUnique(Monster monster)
        {
            return monster != null && Names.Contains(Normalize(monster.OriginalMonsterName));
        }
    }
}
