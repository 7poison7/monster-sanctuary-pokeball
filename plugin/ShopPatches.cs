using HarmonyLib;

namespace MSPokeball
{
    // Poe as bolas a venda (cada uma a partir do seu rank) no comerciante de consumiveis de combate da Torre (cenas
    // KeeperStronghold_*). So acrescenta na lista do menu; o inventario do comerciante nao e alterado.
    [HarmonyPatch(typeof(TradeMenu), "UpdateMenuList")]
    public static class Patch_TradeMenu_UpdateMenuList
    {
        public static void Postfix(TradeMenu __instance, bool ___sell)
        {
            if (___sell || __instance.CouponTrader || __instance.CurrentTrader == null) return;

            bool sellsCombatItems = false;
            foreach (TradeInventory inventory in __instance.CurrentTrader.GetComponents<TradeInventory>())
            {
                foreach (UnityEngine.GameObject item in inventory.TradeItems)
                {
                    if (item != null && item.GetComponent<CombatConsumable>() != null) sellsCombatItems = true;
                }
            }

            string scene = GameController.Instance.CurrentSceneName ?? string.Empty;
            bool add = sellsCombatItems && scene.StartsWith("KeeperStronghold");
            if (!add) return;

            EKeeperRank rank = PlayerController.Instance.Rank.GetKeeperRank();
            foreach (BallType ball in PokeballItem.Balls)
            {
                if (ball.Item != null && rank >= ball.Rank) __instance.PagedMenuList.AddDisplayable(ball.Item);
            }
        }
    }
}
