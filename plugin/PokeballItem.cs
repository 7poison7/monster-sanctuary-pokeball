using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MSPokeball
{
    // Dados de cada tipo de bola. SpriteX = coluna na folha pokeballs_transparente.png.
    public class BallType
    {
        public int Id;
        public string Key;
        public string Name;
        public int SpriteX;
        public float Multiplier;
        public bool Guaranteed;      // captura certa (Master Ball)
        public EKeeperRank Rank;     // rank minimo para aparecer na loja
        public int Price;            // valores provisorios
        public string DescriptionEn; // texto original (tambem e a chave da traducao)
        public string DescriptionPt;
        public string NamePt;         // traducao do nome (so quando difere do ingles)
        
        public CombatConsumable Item;
    }

    // Monta em tempo de execucao os itens (CombatConsumable) e a acao de cada um (BaseAction +
    // ActionCapture), e registra no WorldData do jogo com IDs FIXOS reservados (nao usa o contador
    // dinamico do jogo, pra nao colidir se o jogo atualizar e mudar quantos itens/monstros existem).
    public static class PokeballItem
    {
        // Reservado para o mod: bem acima de qualquer ID que o jogo original usaria.
        public const int ReservedId = 9000001;

        // Textos em ingles sao a chave do LocaData do jogo; o portugues entra como traducao.
        // Idiomas sem traducao (frances, etc.) mostram o ingles. Acentos em \u para nao depender do encoding do arquivo.
        private const string BaseEn = "Throw at a weakened enemy to try to capture it. The chance depends on the target's rarity, current health and buffs/debuffs.";
        private const string BasePt = "Jogue em um inimigo enfraquecido para tentar captur\u00e1-lo. A chance depende da raridade, da vida atual e dos buffs/debuffs do alvo.";

        public static readonly BallType[] Balls =
        {
            new BallType { Id = ReservedId, Key = "pokeball", Name = "Poke Ball", NamePt = "Pok\u00e9bola", SpriteX = 34, Multiplier = 1.0f, Rank = EKeeperRank.KeeperAspirant, Price = 50, DescriptionEn = BaseEn, DescriptionPt = BasePt },
            new BallType { Id = ReservedId + 1, Key = "great", Name = "Great Ball", SpriteX = 50, Multiplier = 1.5f, Rank = EKeeperRank.KeeperSeeker, Price = 150, DescriptionEn = BaseEn + " Capture bonus: x1.5.", DescriptionPt = BasePt + " B\u00f4nus de captura: x1,5." },
            new BallType { Id = ReservedId + 2, Key = "premier", Name = "Premier Ball", SpriteX = 178, Multiplier = 1.75f, Rank = EKeeperRank.KeeperRanger, Price = 300, DescriptionEn = BaseEn + " Capture bonus: x1.75.", DescriptionPt = BasePt + " B\u00f4nus de captura: x1,75." },
            new BallType { Id = ReservedId + 3, Key = "ultra", Name = "Ultra Ball", SpriteX = 82, Multiplier = 2.0f, Rank = EKeeperRank.KeeperChampion, Price = 600, DescriptionEn = BaseEn + " Capture bonus: x2.", DescriptionPt = BasePt + " B\u00f4nus de captura: x2." },
            new BallType { Id = ReservedId + 4, Key = "master", Name = "Master Ball", SpriteX = 98, Multiplier = 1.0f, Guaranteed = true, Rank = EKeeperRank.KeeperMaster, Price = 5000, DescriptionEn = "Throw at an enemy to capture it. Capture is guaranteed.", DescriptionPt = "Jogue em um inimigo para captur\u00e1-lo. A captura \u00e9 garantida." },
        };

        public static bool IsBall(int id)
        {
            return id >= ReservedId && id < ReservedId + Balls.Length;
        }

        public static void EnsureRegistered()
        {
            if (Balls[Balls.Length - 1].Item != null) return;
            GameController gc = GameController.Instance;
            if (gc == null || gc.WorldData == null) return;

            AddTranslations(gc.WorldData);

            for (int i = 0; i < Balls.Length; i++)
            {
                BallType ball = Balls[i];
                if (ball.Item != null) continue;

                Referenceable existing = gc.WorldData.GetReferenceable(ball.Id);
                if (existing != null)
                {
                    ball.Item = existing.GetComponent<CombatConsumable>();
                    continue;
                }

                ball.Item = Create(ball, i);
                Register(gc.WorldData, ball.Item);

                Plugin.Log.LogInfo(ball.Name + " registrada com ID " + ball.Id + ".");
            }

        }

        private static bool _translationsDone;

        // O jogo localiza texto procurando a frase em ingles em WorldData.LocaData (uma coluna por idioma).
        private static void AddTranslations(WorldData world)
        {
            if (_translationsDone) return;
            _translationsDone = true;
            int added = 0;
            foreach (BallType ball in Balls)
            {
                string key = Utils.StandardizeString(ball.DescriptionEn);
                if (world.GetLocaData(key) != null) continue;
                world.LocaData.Add(new LocaDataEntry { Key = key, String = ball.DescriptionEn, Portuguese = ball.DescriptionPt });
                added++;
                if (ball.NamePt != null && world.GetLocaData(ball.Name) == null)
                {
                    world.LocaData.Add(new LocaDataEntry { Key = ball.Name, String = ball.Name, Portuguese = ball.NamePt });
                    added++;
                }
            }
            world.BuildLocaDictionary();
            Plugin.Log.LogInfo("[loca] textos das bolas registrados (5 descricoes + 1 nome): " + added);
        }

        // O jogo monta o cache de IDs no Awake e BuildReferenceablesCache() nao refaz se ja existe,
        // entao o item precisa ser posto direto no cache. Sem isso o save carrega sem as bolas.
        private static void Register(WorldData world, CombatConsumable item)
        {
            world.BuildReferenceablesCache(); // so monta se ainda estiver vazio
            world.Referenceables.Add(item);
            var cache = (Dictionary<int, Referenceable>)AccessTools.Field(typeof(WorldData), "ReferenceableCache").GetValue(world);
            cache[item.ID] = item;
        }

        private static CombatConsumable Create(BallType ball, int index)
        {
            // cada bola precisa da propria acao: o jogo acha o item consumido pelo EffectAction
            GameObject actionGO = new GameObject("MSPokeball_Action_" + ball.Key);
            Object.DontDestroyOnLoad(actionGO);
            BaseAction baseAction = actionGO.AddComponent<BaseAction>();
            // BaseSkill.Name (herdado) tem que ter algo, senao BaseSkill.GetName() -> Utils.LocalizeString(Name)
            // chama key.Contains(...) com key==null e da NullReferenceException. Foi essa excecao que travava
            // a cadeia toda silenciosamente (engolida pela Unity dentro de Monster.StartAction, chamado de
            // dentro do loop de Update do MonoBehaviour) - ver DiagPatches.cs e Contexto do projeto.
            baseAction.Name = ball.Name;
            baseAction.TargetType = ETargetType.SingleEnemy;
            baseAction.Duration = 0.6f;
            baseAction.Mana = 0;
            actionGO.AddComponent<ActionCapture>().BallIndex = index;

            GameObject itemGO = new GameObject("MSPokeball_Item_" + ball.Key);
            Object.DontDestroyOnLoad(itemGO);
            CombatConsumable consumable = itemGO.AddComponent<CombatConsumable>();
            consumable.Name = ball.Name;
            consumable.Description = ball.DescriptionEn;
            consumable.Icon = "icon_potion"; // trocado pelo icone da bola em PokeballIcon
            consumable.Price = ball.Price;
            consumable.EffectAction = actionGO;
            consumable.ID = ball.Id;
            return consumable;
        }
    }
}
