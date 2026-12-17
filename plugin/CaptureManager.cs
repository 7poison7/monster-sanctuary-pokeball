using System.Collections.Generic;

namespace MSPokeball
{
    // Guarda quem foi capturado nesta batalha para, no fim dela, entrar na reserva com nivel/skill tree
    // atuais. A insercao na reserva de verdade ainda nao esta implementada (proximo passo do projeto) -
    // por enquanto so registra e loga, para confirmar que a captura em si esta funcionando primeiro.
    public static class CaptureManager
    {
        public static readonly List<Monster> PendingThisBattle = new List<Monster>();

        public static void RegisterCapture(Monster monster)
        {
            PendingThisBattle.Add(monster);
            Plugin.Log.LogInfo("Capturado (pendente de ir pra reserva no fim da batalha): "
                + monster.OriginalMonsterName + " nivel " + monster.Level);
        }

        public static void ClearAfterBattle()
        {
            PendingThisBattle.Clear();
        }
    }
}
