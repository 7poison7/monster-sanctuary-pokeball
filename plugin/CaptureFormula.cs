namespace MSPokeball
{
    // Fórmula de chance de captura. Valores de referência são um primeiro chute aprovado pelo usuário
    // para testar e ajustar ("chuta valores e testamos"). Ver C:\Cerebro\Projetos\Monster Sanctuary Pokebola.
    // Mantida pura (sem chamadas de API do jogo) para ser fácil de testar e ajustar isoladamente.
    public static class CaptureFormula
    {
        public const float MinChance = 0.03f;
        public const float MaxChance = 0.95f;
        public static float LastRaw; // chance antes do piso/teto, so para o log

        // Multiplicador por % de vida atual do alvo (faixas, não interpolado).
        public static float GetBaseChanceByHealthPercent(float hpPercent)
        {
            if (hpPercent <= 0.10f) return 0.90f;
            if (hpPercent <= 0.20f) return 0.75f;
            if (hpPercent <= 0.40f) return 0.55f;
            if (hpPercent <= 0.60f) return 0.35f;
            if (hpPercent <= 0.80f) return 0.25f;
            return 0.15f;
        }

        // bandIndex: 0 = primeiros ~20% do bestiário (menos raro) .. 4 = últimos ~20% (mais raro).
        public static float GetRarityFactor(int bandIndex)
        {
            switch (bandIndex)
            {
                case 0: return 1.0f;
                case 1: return 0.8f;
                case 2: return 0.6f;
                case 3: return 0.45f;
                default: return 0.3f;
            }
        }

        public static float Calculate(
            float targetHpPercent,
            int rarityBandIndex,
            float totalBuffStrength,
            float totalDebuffStrength,
            bool isChampion,
            bool isUniqueChampion,
            float ballMultiplier,
            float shieldPercent = 0f)
        {
            float chance = GetBaseChanceByHealthPercent(targetHpPercent);
            chance *= GetRarityFactor(rarityBandIndex);

            float buffDebuffAdjust = 1f - 0.05f * totalBuffStrength + 0.05f * totalDebuffStrength;
            chance *= buffDebuffAdjust;

            // Escudo (Monster.Shield, vida extra que o monstro aplica em si) dificulta a captura:
            // escudo igual a vida maxima corta a chance pela metade.
            if (shieldPercent > 1f) shieldPercent = 1f;
            if (shieldPercent > 0f) chance *= 1f - 0.5f * shieldPercent;

            if (isChampion)
            {
                chance *= 0.35f;
                if (isUniqueChampion) chance *= 0.6f;
            }

            chance *= ballMultiplier;

            LastRaw = chance;
            if (chance < MinChance) chance = MinChance;
            if (chance > MaxChance) chance = MaxChance;
            return chance;
        }
    }
}
