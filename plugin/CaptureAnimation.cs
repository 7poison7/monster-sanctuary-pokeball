using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.IO;

namespace MSPokeball
{
    // Toca a sequencia visual de captura: bola sai do caster girando ate o alvo, abre com 3 particulas,
    // alvo flutua/fica branco/encolhe pra dentro da bola, bola cai e balanca (1-3x conforme a chance),
    // e termina em sucesso (escurece + estrelas + volta a cor) ou falha (alvo sai fazendo o inverso).
    // So no final (via onComplete) que a captura de verdade (ModifyHealth + RegisterCapture) deve rodar.
    //
    // IMPORTANTE: este jogo usa 2D Toolkit (tk2d), nao o SpriteRenderer/Sprite nativos da Unity pra
    // desenhar monstros. O visual de cada Monster fica no proprio GameObject dele, exposto publicamente
    // em Monster.Sprite (tipo tk2dClippedSprite, que herda de tk2dBaseSprite). Pra cor usamos
    // Monster.Sprite.color direto (mesma API que o proprio jogo usa, ex: GameDefines.WhiteZeroA pra
    // esconder um monstro sem desativar o GameObject). Pra profundidade/ordem de desenho usamos
    // tk2dBaseSprite.SortingOrder (nao ha sorting layers nomeadas neste jogo, tudo roda na layer
    // "Default" com sortingOrder numerico controlando a ordem).
    public class CaptureAnimation : MonoBehaviour
    {
        private const float FLIGHT_DURATION = 0.6f;
        // Arco do arremesso, em unidades de mundo (pixels): altura = distancia * fator, entre min e max.
        private const float ARC_HEIGHT_FACTOR = 0.18f;
        private const float ARC_HEIGHT_MIN = 16f;
        private const float ARC_HEIGHT_MAX = 40f;
        private const float OPEN_DURATION = 0.15f;
        private const float ABSORB_DURATION = 0.65f;
        private const float SHAKE_DURATION_PER = 0.25f;
        private const float SHAKE_ANGLE = 25f;
        private const float FALL_DURATION = 0.4f;
        private const float SUCCESS_FLASH_DURATION = 0.5f;
        private const float FAIL_REVERSE_DURATION = 0.5f;

        // Offset grande o suficiente pra garantir que nossos elementos desenham na frente de tudo,
        // sem depender de conhecer o sortingOrder exato que o jogo usa internamente.
        private const int SORTING_ORDER_OFFSET = 5000;

        private const string POKEBALL_RESOURCE_NAME = "MSPokeball.assets.pokeballs_transparente.png";
        private const int SPRITE_Y = 21; // coordenadas do PNG (origem topo-esquerdo, Y pra baixo)
        private const int SPRITE_WIDTH = 12;
        private const int SPRITE_HEIGHT = 13;
        private const int TEXTURE_WIDTH = 192;
        private const int TEXTURE_HEIGHT = 100;
        private const float OPEN_FRAME_DURATION = 0.08f;

        internal class BallSprites
        {
            public Sprite Closed, HalfOpen, Open;
        }

        private static readonly Dictionary<int, BallSprites> _sprites = new Dictionary<int, BallSprites>();
        private static Texture2D _sheet;

        private static Texture2D GetSheet()
        {
            if (_sheet != null) return _sheet;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(POKEBALL_RESOURCE_NAME))
            {
                if (stream == null)
                {
                    Plugin.Log.LogError($"[CaptureAnimation] Embedded resource nao encontrado: {POKEBALL_RESOURCE_NAME}");
                    return null;
                }
                byte[] imageData = new byte[stream.Length];
                stream.Read(imageData, 0, imageData.Length);
                Texture2D texture = new Texture2D(TEXTURE_WIDTH, TEXTURE_HEIGHT, TextureFormat.RGBA32, false);
                texture.LoadImage(imageData);
                texture.filterMode = FilterMode.Point;
                _sheet = texture;
            }
            return _sheet;
        }

        // spriteX = coluna da bola na folha. Unity usa origem embaixo-esquerda.
        internal static BallSprites GetSprites(int spriteX)
        {
            BallSprites sprites;
            if (_sprites.TryGetValue(spriteX, out sprites)) return sprites;

            try
            {
                Texture2D texture = GetSheet();
                if (texture == null) return null;

                sprites = new BallSprites();
                sprites.Closed = Sprite.Create(texture, new Rect(spriteX, TEXTURE_HEIGHT - (SPRITE_Y + SPRITE_HEIGHT), SPRITE_WIDTH, SPRITE_HEIGHT), new Vector2(0.5f, 0.5f), 1f);
                // mesma coluna: linha 2 = entreaberta (y=38, 13px), linha 3 = aberta (y=55, 16px).
                // Pivo a 6.5px da base pra metade de baixo da bola ficar parada ao abrir.
                sprites.HalfOpen = Sprite.Create(texture, new Rect(spriteX, TEXTURE_HEIGHT - 51, SPRITE_WIDTH, 13), new Vector2(0.5f, 6.5f / 13f), 1f);
                sprites.Open = Sprite.Create(texture, new Rect(spriteX, TEXTURE_HEIGHT - 71, SPRITE_WIDTH, 16), new Vector2(0.5f, 6.5f / 16f), 1f);
                _sprites[spriteX] = sprites;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"[CaptureAnimation] Falha ao carregar sprite da bola: {e}");
                return null;
            }
            return sprites;
        }

        private static GameObject CreateParticle(Vector3 position, Color color, float size, int layer, int sortingLayerID, int sortingOrder)
        {
            GameObject particle = new GameObject("CaptureParticle");
            particle.transform.position = position;
            particle.layer = layer;

            SpriteRenderer sr = particle.AddComponent<SpriteRenderer>();
            sr.sprite = CreateCircleSprite(color, 8);
            sr.sortingLayerID = sortingLayerID;
            sr.sortingOrder = sortingOrder;
            particle.transform.localScale = Vector3.one * size;

            return particle;
        }

        private static Sprite CreateCircleSprite(Color color, int size = 8)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float radius = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    pixels[y * size + x] = dist <= radius
                        ? new Color(color.r, color.g, color.b, 1f - (dist / radius))
                        : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            tex.filterMode = FilterMode.Point;

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        private static Sprite CreateStarSprite(Color color, int size = 12)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 dir = new Vector2(x, y) - center;
                    float angle = Mathf.Atan2(dir.y, dir.x);
                    float dist = dir.magnitude;
                    float maxDist = size * 0.5f;
                    float starRadius = maxDist * (0.5f + 0.5f * Mathf.Cos(5 * angle));
                    float alpha = (dist <= starRadius) ? (1f - dist / maxDist) : 0f;
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            tex.filterMode = FilterMode.Point;

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        public static IEnumerator PlayCaptureAnimation(
            MonoBehaviour coroutineHost,
            Monster caster,
            Monster target,
            float captureChance,
            int spriteX,
            System.Action<bool> onComplete)
        {
            Plugin.Log.LogInfo($"[CaptureAnimation] Iniciando animacao: chance={captureChance:0.00}");

            BallSprites sprites = GetSprites(spriteX);
            Sprite pokeballSprite = sprites != null ? sprites.Closed : null;
            if (pokeballSprite == null)
            {
                Plugin.Log.LogError("[CaptureAnimation] Sprite da pokebola nao carregou, pulando animacao.");
                onComplete?.Invoke(false);
                yield break;
            }

            GameObject ballGO = new GameObject("CaptureBall");
            ballGO.transform.position = caster.transform.position;

            // Layer/sorting copiados do proprio alvo (target.Sprite e o tk2dClippedSprite publico do
            // Monster, que fica no MESMO GameObject - GetComponent, nao GetComponentInChildren). Bug
            // anterior (2026-12-10): o jogo usa 2D Toolkit, entao nao existe SpriteRenderer nem
            // sorting layer nomeada - a busca antiga sempre retornava nulo e a bola nunca aparecia.
            int refLayer = target.gameObject.layer;
            Renderer targetUnityRenderer = target.GetComponent<Renderer>();
            int refSortingLayerID = targetUnityRenderer != null ? targetUnityRenderer.sortingLayerID : 0;
            int refSortingOrder = (target.Sprite != null ? target.Sprite.SortingOrder : 0) + SORTING_ORDER_OFFSET;

            Plugin.Log.LogInfo($"[CaptureAnimation] Referencia de renderizacao (tk2d): layer={refLayer} sortingLayerID={refSortingLayerID} sortingOrderBase={refSortingOrder}");
            Plugin.Log.LogInfo($"[CaptureAnimation] Diagnostico de escala/posicao: casterPos={caster.transform.position} targetPos={target.transform.position} targetScale={target.transform.localScale} targetBoundsSize={(target.Sprite != null ? target.Sprite.GetUntrimmedBounds().size.ToString() : "null")} ballScale={Vector3.one * 0.8f} ballSpriteBounds={pokeballSprite.bounds.size}");

            ballGO.layer = refLayer;
            SpriteRenderer ballSR = ballGO.AddComponent<SpriteRenderer>();
            ballSR.sprite = pokeballSprite;
            ballSR.sortingLayerID = refSortingLayerID;
            ballSR.sortingOrder = refSortingOrder;
            ballGO.transform.localScale = Vector3.one * 0.8f;

            Vector3 targetOriginalPos = target.transform.position;
            Vector3 targetOriginalScale = target.transform.localScale;
            Color targetOriginalColor = target.Sprite != null ? target.Sprite.color : Color.white;

            bool success = captureChance >= 1f || Random.Range(0f, 1f) < captureChance;
            int shakeCount = CalculateShakeCount(captureChance);

            Plugin.Log.LogInfo($"[CaptureAnimation] Resultado: {(success ? "CAPTUROU" : "FALHOU")}, balancos={shakeCount}");

            // 1) bola voa girando ate o alvo
            Vector3 startPos = caster.transform.position;
            Vector3 endPos = target.transform.position + Vector3.up * 0.5f;
            float arcHeight = Mathf.Clamp(Mathf.Abs(endPos.x - startPos.x) * ARC_HEIGHT_FACTOR, ARC_HEIGHT_MIN, ARC_HEIGHT_MAX);
            float elapsed = 0f;

            while (elapsed < FLIGHT_DURATION)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / FLIGHT_DURATION);
                // parabola: 0 nas pontas, arcHeight no meio do caminho
                ballGO.transform.position = Vector3.Lerp(startPos, endPos, t) + Vector3.up * (4f * arcHeight * t * (1f - t));
                ballGO.transform.Rotate(0f, 0f, 720f * Time.deltaTime);
                yield return null;
            }
            ballGO.transform.position = endPos;
            ballGO.transform.rotation = Quaternion.identity; // sem isso a bola abre torta
            ballSR.sprite = sprites.HalfOpen;
            yield return new WaitForSeconds(OPEN_FRAME_DURATION);
            ballSR.sprite = sprites.Open;

            // 2) bola abre - 3 particulas se espalhando
            List<GameObject> burstParticles = new List<GameObject>();
            for (int i = 0; i < 3; i++)
            {
                burstParticles.Add(CreateParticle(endPos, new Color(1f, 0.9f, 0.5f, 1f), 0.2f, refLayer, refSortingLayerID, refSortingOrder + 1));
            }

            Vector3[] burstDirections = {
                new Vector3(-1f, 0.5f, 0f).normalized,
                new Vector3(1f, 0.5f, 0f).normalized,
                new Vector3(0f, 1f, 0f).normalized
            };

            elapsed = 0f;
            while (elapsed < OPEN_DURATION)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / OPEN_DURATION;
                for (int i = 0; i < 3; i++)
                {
                    if (burstParticles[i] != null)
                    {
                        burstParticles[i].transform.position = Vector3.Lerp(endPos, endPos + burstDirections[i] * 1.5f, t);
                        SpriteRenderer sr = burstParticles[i].GetComponent<SpriteRenderer>();
                        if (sr != null)
                        {
                            Color c = sr.color;
                            c.a = 1f - t;
                            sr.color = c;
                        }
                    }
                }
                yield return null;
            }
            foreach (var p in burstParticles) { if (p != null) Object.Destroy(p); }
            burstParticles.Clear();

            // 3) alvo flutua, fica branco, encolhe pra dentro da bola
            // some com a barra de vida e as auras enquanto ele estiver na bola
            target.HealthBar?.Hide();
            foreach (ParticleSystem effect in target.ParticleEffects)
            {
                effect.Stop();
                effect.Clear();
            }
            Vector3 absorbTargetPos = ballGO.transform.position;
            Vector3 targetStartPos = target.transform.position;
            Vector3 targetFloatPos = targetStartPos + Vector3.up * 1.5f;

            float floatPhaseDuration = ABSORB_DURATION * 0.3f;
            elapsed = 0f;
            while (elapsed < floatPhaseDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / floatPhaseDuration;
                target.transform.position = Vector3.Lerp(targetStartPos, targetFloatPos, t);
                yield return null;
            }

            float absorbPhaseDuration = ABSORB_DURATION * 0.7f;
            Vector3 absorbStartPos = target.transform.position;
            elapsed = 0f;
            while (elapsed < absorbPhaseDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / absorbPhaseDuration;
                t = t * t;

                target.transform.position = Vector3.Lerp(absorbStartPos, absorbTargetPos, t);
                float scale = Mathf.Lerp(1f, 0.05f, t);
                target.transform.localScale = targetOriginalScale * scale;

                if (target.Sprite != null)
                {
                    target.Sprite.color = Color.Lerp(targetOriginalColor, Color.white, t);
                }
                yield return null;
            }

            // Esconde o alvo (alpha 0, igual GameDefines.WhiteZeroA que o proprio jogo usa) em vez de
            // desativar o GameObject - mantem o Monster "vivo" pro resto da logica de combate funcionar.
            if (target.Sprite != null)
            {
                target.Sprite.color = new Color(1f, 1f, 1f, 0f);
            }
            target.transform.localScale = targetOriginalScale * 0.05f;
            target.transform.position = absorbTargetPos;

            ballSR.sprite = sprites.HalfOpen;
            yield return new WaitForSeconds(OPEN_FRAME_DURATION);
            ballSR.sprite = pokeballSprite;

            // 4) bola cai no chao e balanca (1-3x conforme a chance)
            Vector3 ballStartPos = ballGO.transform.position;
            Vector3 ballGroundPos = new Vector3(ballStartPos.x, targetOriginalPos.y - 0.1f, ballStartPos.z);
            elapsed = 0f;
            while (elapsed < FALL_DURATION)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / FALL_DURATION;
                t = 1f - Mathf.Pow(1f - t, 3f);
                ballGO.transform.position = Vector3.Lerp(ballStartPos, ballGroundPos, t);
                yield return null;
            }
            ballGO.transform.position = ballGroundPos;

            for (int shake = 0; shake < shakeCount; shake++)
            {
                float halfShakeDuration = SHAKE_DURATION_PER * 0.5f;

                elapsed = 0f;
                while (elapsed < halfShakeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / halfShakeDuration;
                    ballGO.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, SHAKE_ANGLE, t));
                    yield return null;
                }

                elapsed = 0f;
                while (elapsed < halfShakeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / halfShakeDuration;
                    ballGO.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(SHAKE_ANGLE, -SHAKE_ANGLE, t));
                    yield return null;
                }

                elapsed = 0f;
                while (elapsed < halfShakeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / halfShakeDuration;
                    ballGO.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-SHAKE_ANGLE, 0f, t));
                    yield return null;
                }
            }
            ballGO.transform.rotation = Quaternion.identity;

            if (success)
            {
                // 5a) sucesso: escurece, solta estrelas, volta a cor, so entao resolve a captura de verdade
                Color originalBallColor = ballSR.color;
                Color darkColor = new Color(0.3f, 0.1f, 0.1f, 1f);

                elapsed = 0f;
                while (elapsed < SUCCESS_FLASH_DURATION * 0.5f)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / (SUCCESS_FLASH_DURATION * 0.5f);
                    ballSR.color = Color.Lerp(originalBallColor, darkColor, t);
                    yield return null;
                }

                List<GameObject> starParticles = new List<GameObject>();
                Vector3[] starDirections = new Vector3[5];
                for (int i = 0; i < 5; i++)
                {
                    GameObject star = new GameObject("CaptureStar");
                    star.transform.position = ballGO.transform.position;
                    star.layer = refLayer;
                    SpriteRenderer starSR = star.AddComponent<SpriteRenderer>();
                    starSR.sprite = CreateStarSprite(new Color(1f, 0.9f, 0.3f, 1f), 16);
                    starSR.sortingLayerID = refSortingLayerID;
                    starSR.sortingOrder = refSortingOrder + 2;
                    star.transform.localScale = Vector3.one * 0.3f;
                    starParticles.Add(star);
                    float angle = (i * 360f / 5f) * Mathf.Deg2Rad;
                    starDirections[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                }

                elapsed = 0f;
                while (elapsed < SUCCESS_FLASH_DURATION * 0.5f)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / (SUCCESS_FLASH_DURATION * 0.5f);
                    for (int i = 0; i < 5; i++)
                    {
                        if (starParticles[i] != null)
                        {
                            starParticles[i].transform.position = ballGO.transform.position + starDirections[i] * (t * 2f);
                            starParticles[i].transform.Rotate(0f, 0f, 360f * Time.deltaTime);
                            SpriteRenderer sr = starParticles[i].GetComponent<SpriteRenderer>();
                            if (sr != null)
                            {
                                Color c = sr.color;
                                c.a = 1f - t;
                                sr.color = c;
                            }
                        }
                    }
                    yield return null;
                }
                foreach (var s in starParticles) { if (s != null) Object.Destroy(s); }

                elapsed = 0f;
                while (elapsed < SUCCESS_FLASH_DURATION * 0.5f)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / (SUCCESS_FLASH_DURATION * 0.5f);
                    ballSR.color = Color.Lerp(darkColor, originalBallColor, t);
                    yield return null;
                }
                ballSR.color = originalBallColor;

                onComplete?.Invoke(true);

                yield return new WaitForSeconds(0.5f);

                elapsed = 0f;
                Color ballColor = ballSR.color;
                while (elapsed < 0.5f)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / 0.5f;
                    Color c = ballColor;
                    c.a = 1f - t;
                    ballSR.color = c;
                    yield return null;
                }
                Object.Destroy(ballGO);
            }
            else
            {
                // 5b) falha: alvo sai fazendo o inverso da entrada, combate continua
                ballSR.sprite = sprites.HalfOpen;
                yield return new WaitForSeconds(OPEN_FRAME_DURATION);
                ballSR.sprite = sprites.Open;
                Vector3 failStartPos = target.transform.position;
                Vector3 failStartScale = target.transform.localScale;
                Color failStartColor = target.Sprite != null ? target.Sprite.color : Color.white;
                elapsed = 0f;
                while (elapsed < FAIL_REVERSE_DURATION)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / FAIL_REVERSE_DURATION;
                    t = 1f - (1f - t) * (1f - t);

                    target.transform.position = Vector3.Lerp(failStartPos, targetOriginalPos, t);
                    target.transform.localScale = Vector3.Lerp(failStartScale, targetOriginalScale, t);
                    if (target.Sprite != null)
                    {
                        target.Sprite.color = Color.Lerp(failStartColor, targetOriginalColor, t);
                    }
                    yield return null;
                }

                target.transform.position = targetOriginalPos;
                target.transform.localScale = targetOriginalScale;
                if (target.Sprite != null)
                {
                    target.Sprite.color = targetOriginalColor;
                }

                // falhou: devolve a barra de vida e as auras
                if (target.HealthBar != null) target.StateManager.ShowHealthbar();
                foreach (ParticleSystem effect in target.ParticleEffects) effect.Play();

                Object.Destroy(ballGO);
                onComplete?.Invoke(false);
            }
        }

        // chance alta = menos balancos (perto de 1), chance baixa = mais balancos (perto de 3)
        private static int CalculateShakeCount(float chance)
        {
            return Mathf.Clamp(Mathf.RoundToInt(3f - chance * 2f), 1, 3);
        }
    }
}
