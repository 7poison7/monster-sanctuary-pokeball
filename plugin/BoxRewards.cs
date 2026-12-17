using System.Collections.Generic;
using UnityEngine;

namespace MSPokeball
{
    // Poe uma bola na lista de sorteio de cada Reward Box (so em memoria; o sorteio do jogo e
    // uniforme, entao a chance e 1 / total de itens da caixa). Quanto melhor a caixa, melhor a bola.
    public static class BoxRewards
    {
        // trecho do nome da caixa -> posicao em PokeballItem.Balls
        private static readonly KeyValuePair<string, int>[] Table =
        {
            new KeyValuePair<string, int>("Reward Box lvl 1", 0), // Pokebola
            new KeyValuePair<string, int>("Reward Box lvl 2", 1), // Great
            new KeyValuePair<string, int>("Reward Box lvl 3", 2), // Premier
            new KeyValuePair<string, int>("Reward Box lvl 4", 3), // Ultra
            new KeyValuePair<string, int>("Reward Box lvl 5", 3), // Ultra
            new KeyValuePair<string, int>("Reward Box X", 4),     // Master
        };
        private static bool _done;

        public static void Apply()
        {
            if (_done || PokeballItem.Balls[PokeballItem.Balls.Length - 1].Item == null) return;
            _done = true;

            foreach (Referenceable referenceable in GameController.Instance.WorldData.Referenceables)
            {
                LootBox box = referenceable as LootBox;
                if (box == null || box.Loot == null) continue;
                foreach (KeyValuePair<string, int> entry in Table)
                {
                    if (box.Name != entry.Key && box.gameObject.name != entry.Key) continue;
                    BallType ball = PokeballItem.Balls[entry.Value];
                    box.Loot.Add(ball.Item.gameObject);
                    break;
                }
            }
        }
    }
}
