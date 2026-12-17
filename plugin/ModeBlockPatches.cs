using HarmonyLib;

namespace MSPokeball
{
    // A Pokebola so vale contra monstros do mundo (selvagens e campeao). Em batalha de Keeper, online,
    // desafio de campeao, arena infinita e lutas de NPC por script (ex.: Buran) ela aparece desativada
    // no menu de itens do combate.
    [HarmonyPatch(typeof(CombatItemMenu), "Open")]
    public static class Patch_CombatItemMenu_Open
    {
        public static void Postfix(CombatItemMenu __instance)
        {
            MonsterEncounter encounter = CombatController.Instance.CurrentEncounter;
            // Lutas de NPC (ex.: Buran) vem marcadas como Normal. IsCombatNormalEncounter so e true
            // quando a luta comecou encostando num monstro selvagem (script/dialogo/duelo passam false).
            bool wild = encounter.IsNormalEncounter && encounter.IsCombatNormalEncounter;
            bool champion = encounter.EncounterType == EEncounterType.Champion;
            bool allowed = encounter.Trainer == null && (wild || champion);
            if (allowed) return;

            foreach (var list in __instance.MenuList.Lists)
            {
                foreach (MenuListItem menuItem in list)
                {
                    InventoryItem item = menuItem.Displayable as InventoryItem;
                    if (item != null && PokeballItem.IsBall(item.Item.ID)) menuItem.SetDisabled(disabled: true);
                }
            }
        }
    }
}
