using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MSPokeball
{
    // Cria em runtime o icone do item: pokebola fechada com o vermelho trocado pelas cores do
    // "icon_potion", registrado como sprite novo no atlas de icones do jogo (tk2d). Nada do jogo e
    // salvo no mod; as cores sao lidas na hora.
    public static class PokeballIcon
    {
        private static bool _done;

        // um icone por bola, chamado todo frame ate os itens e o atlas existirem
        public static void ApplyAll()
        {
            if (_done || PokeballItem.Balls[PokeballItem.Balls.Length - 1].Item == null
                || Prefabs.Instance == null || Prefabs.Instance.IconsSpriteCollection == null) return;
            _done = true; // uma tentativa so; se falhar fica o icone de pocao
            foreach (BallType ball in PokeballItem.Balls)
            {
                try
                {
                    string iconName = "icon_ms" + ball.Key;
                    Create(Prefabs.Instance.IconsSpriteCollection.inst, ball, iconName);
                    ball.Item.Icon = iconName;
                    Plugin.Log.LogInfo("[icone] icone criado: " + ball.Name);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("[icone] falhou em " + ball.Name + ", mantendo icone de pocao: " + e);
                }
            }
        }

        private static void Create(tk2dSpriteCollectionData collection, BallType ball, string iconName)
        {
            tk2dSpriteDefinition potion = collection.GetSpriteDefinition("icon_potion");
            if (potion == null || potion.uvs.Length != 4 || potion.positions.Length != 4)
                throw new Exception("icon_potion nao achado ou nao e um quad simples");

            Texture2D potionPixels = ReadSprite(potion);
            Texture2D pixels = Extract(CaptureAnimation.GetSprites(ball.SpriteX).Closed, ball.Key);

            Texture2D icon = PutOnTile(pixels, potionPixels);

            Material material = new Material(potion.materialInst);
            material.mainTexture = icon;

            var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            var def = (tk2dSpriteDefinition)clone.Invoke(potion, null);
            def.name = iconName;
            def.uvs = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            def.normalizedUvs = def.uvs;
            def.flipped = tk2dSpriteDefinition.FlipMode.None;
            def.material = material;
            def.materialInst = material;
            def.materialId = collection.materials.Length;

            collection.materials = Append(collection.materials, material);
            collection.materialInsts = Append(collection.materialInsts, material);
            collection.spriteDefinitions = Append(collection.spriteDefinitions, def);
            collection.ClearDictionary();
        }

        // mesmo quadradinho dos outros itens: borda do icone da pocao, frasco apagado com a cor do fundo
        private static Texture2D PutOnTile(Texture2D ball, Texture2D potion)
        {
            Texture2D tile = new Texture2D(potion.width, potion.height, TextureFormat.RGBA32, false);
            tile.filterMode = FilterMode.Point;
            tile.wrapMode = TextureWrapMode.Clamp;
            tile.SetPixels(potion.GetPixels());
            Color background = potion.GetPixel(2, 2);
            for (int y = 1; y < tile.height - 1; y++)
            {
                for (int x = 1; x < tile.width - 1; x++) tile.SetPixel(x, y, background);
            }

            int offsetX = (tile.width - ball.width) / 2;
            int offsetY = (tile.height - ball.height) / 2;
            for (int y = 0; y < ball.height; y++)
            {
                for (int x = 0; x < ball.width; x++)
                {
                    Color c = ball.GetPixel(x, y);
                    if (c.a > 0.5f) tile.SetPixel(offsetX + x, offsetY + y, c);
                }
            }
            tile.Apply();
            return tile;
        }

        // copia os pixels de um sprite do atlas (que nao e legivel direto pela CPU)
        private static Texture2D ReadSprite(tk2dSpriteDefinition def)
        {
            Texture atlas = def.materialInst.mainTexture;
            RenderTexture rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(atlas, rt);
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            // uvs[0]=baixo-esquerda, [1]=baixo-direita, [2]=cima-esquerda (vale tambem se estiver girado)
            Vector2 size = new Vector2(atlas.width, atlas.height);
            Vector2 right = def.uvs[1] - def.uvs[0];
            Vector2 up = def.uvs[2] - def.uvs[0];
            int w = Mathf.RoundToInt(Vector2.Scale(right, size).magnitude);
            int h = Mathf.RoundToInt(Vector2.Scale(up, size).magnitude);
            Texture2D result = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 uv = def.uvs[0] + right * ((x + 0.5f) / w) + up * ((y + 0.5f) / h);
                    result.SetPixel(x, y, copy.GetPixel((int)(uv.x * atlas.width), (int)(uv.y * atlas.height)));
                }
            }
            result.Apply();
            UnityEngine.Object.Destroy(copy);
            return result;
        }

        // Icones do jogo sao em tons de cinza: o vermelho da metade de cima vira cinza, tomando como
        // base o branco/cinza da metade de baixo da bola (um pouco mais escuro pra separar as metades).
        private static Texture2D Extract(Sprite ballSprite, string key)
        {
            Rect r = ballSprite.textureRect;
            Color32[] source = ballSprite.texture.GetPixels32();
            int width = (int)r.width, height = (int)r.height;
            Color32[] ball = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color32 c = source[((int)r.y + y) * ballSprite.texture.width + (int)r.x + x];
                    if (c.a > 127)
                    {
                        // a comum mantem o mapa aprovado; as outras viram cinza pela luminosidade
                        if (key != "pokeball") c = Detail(c, key);
                        else if (c.r > c.g * 1.4f && c.r > c.b * 1.4f) c = ToGray(c);
                    }
                    if (c.a > 127) c = Paint(c, key, x, height - 1 - y);
                    ball[y * width + x] = c;
                }
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Point;
            result.wrapMode = TextureWrapMode.Clamp;
            result.SetPixels32(ball);
            result.Apply();
            return result;
        }

        // Great e Master tem o mesmo desenho (duas manchas rosa): na Great elas ficam escuras sobre base clara.

        private static Color32 Detail(Color32 c, string key)
        {
            bool pink = c.r > c.g * 1.4f && c.r > c.b * 1.1f && c.b > c.g;
            if (key == "great")
            {
                if (pink && c.r > 150) return new Color32(0x40, 0x40, 0x40, c.a);
                if (c.b > c.r + 30) return new Color32((byte)Mathf.Min(255, c.r + 70), (byte)Mathf.Min(255, c.r + 70), (byte)Mathf.Min(255, c.r + 70), c.a);
            }
            return Luminance(c);
        }

        // Topo redesenhado a mao (simetrico), linha a linha a partir do alto do sprite.
        // '.' mantem o pixel; K preto, L listra clara, H brilho, B base escura, P mancha clara.
        private static readonly Dictionary<string, string[]> TopArt = new Dictionary<string, string[]>
        {
            { "ultra", new[] {
                "............",
                "............",
                "..LLKKKKLL..",
                "..LHKKKKLL..",
                ".KLLKKKKLLK.",
                ".KLLK..KLLK.",
                "..LL....LL.." } },
            { "master", new[] {
                "............",
                "....BBBB....",
                "..PPBBBBPP..",
                ".PPPBBBBPPP.",
                ".PPBBBBBBPP.",
                ".BBBB..BBBB.",
                "..BB....BB.." } },
        };

        private static Color32 Paint(Color32 c, string key, int x, int row)
        {
            string[] art;
            if (!TopArt.TryGetValue(key, out art) || row >= art.Length || x >= art[row].Length) return c;
            byte v;
            switch (art[row][x])
            {
                case 'K': v = 0x18; break;
                case 'L': v = 0xB8; break;
                case 'H': v = 0xF8; break;
                case 'B': v = 0x60; break;
                case 'P': v = 0xE0; break;
                default: return c;
            }
            return new Color32(v, v, v, c.a);
        }

        // cores viram cinza um pouco escurecido, pra separar da metade branca; preto/branco/cinza ficam
        private static Color32 Luminance(Color32 c)
        {
            if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) < 40) return c;
            byte v = (byte)((0.299f * c.r + 0.587f * c.g + 0.114f * c.b) * 0.8f);
            return new Color32(v, v, v, c.a);
        }

        // tons do sprite: 800000, A80000, D02828, F89878 (do mais escuro ao brilho)
        private static Color32 ToGray(Color32 red)
        {
            byte v;
            if (red.r < 150) v = 0x58;
            else if (red.r < 190) v = 0x70;
            else if (red.r < 230) v = 0x90;
            else v = 0xC4;
            return new Color32(v, v, v, red.a);
        }

        private static T[] Append<T>(T[] array, T item)
        {
            var list = new List<T>(array);
            list.Add(item);
            return list.ToArray();
        }
    }
}
