using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        // Graphics window, lighting tab: sun glare and lens flare (all languages).
        private void AddFlareEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de":
                    t = new[]
                    {
                        "Sonnenblendung (%)",
                        "Wie stark das Bild blendet, wenn du in Richtung Sonne schaust: 100 % = Spielwert, 0 % = keine zusätzliche Blendung, bis 200 %. Senkt oder erhöht Bloom und Linsenschmutz nur, solange die Sonne im Bild ist, und geht weich über wie ein Auge, das sich anpasst. Nachts und bei ausgeschaltetem Bloom ohne Wirkung.",
                        "Lens Flare (%)",
                        "Helligkeit der Lens Flares (farbige Ringe und Flecken in Richtung Sonne): 100 % = Spielwert, 0 % = aus, bis 300 %. Wirkt auch auf Lens Flares anderer Mods.",
                        "Lens-Flare-Größe (%)",
                        "Größe der Lens-Flare-Elemente: 100 % = Spielwert, 25–300 %.",
                    };
                    break;
                case "es":
                    t = new[]
                    {
                        "Deslumbramiento solar (%)",
                        "Cuánto deslumbra la imagen al mirar hacia el sol: 100 % = valor del juego, 0 % = sin deslumbramiento adicional, hasta 200 %. Reduce o aumenta el bloom y la suciedad de lente solo mientras el sol está en pantalla, con una transición suave como un ojo que se adapta. Sin efecto de noche ni con el bloom desactivado.",
                        "Destello de lente (%)",
                        "Brillo de los destellos de lente (anillos y manchas de color hacia el sol): 100 % = valor del juego, 0 % = desactivado, hasta 300 %. También afecta a los destellos de otros mods.",
                        "Tamaño del destello de lente (%)",
                        "Tamaño de los elementos del destello de lente: 100 % = valor del juego, 25–300 %.",
                    };
                    break;
                case "fr":
                    t = new[]
                    {
                        "Éblouissement solaire (%)",
                        "Intensité de l’éblouissement quand on regarde vers le soleil : 100 % = valeur du jeu, 0 % = aucun éblouissement supplémentaire, jusqu’à 200 %. Réduit ou augmente le bloom et la saleté de l’objectif uniquement quand le soleil est à l’écran, avec une transition douce comme un œil qui s’adapte. Sans effet la nuit ou avec le bloom désactivé.",
                        "Reflet d’objectif (%)",
                        "Luminosité des reflets d’objectif (anneaux et taches colorés vers le soleil) : 100 % = valeur du jeu, 0 % = désactivé, jusqu’à 300 %. Agit aussi sur les reflets d’autres mods.",
                        "Taille du reflet d’objectif (%)",
                        "Taille des éléments du reflet d’objectif : 100 % = valeur du jeu, 25–300 %.",
                    };
                    break;
                case "it":
                    t = new[]
                    {
                        "Abbagliamento solare (%)",
                        "Quanto abbaglia l’immagine guardando verso il sole: 100 % = valore del gioco, 0 % = nessun abbagliamento aggiuntivo, fino a 200 %. Riduce o aumenta bloom e sporco della lente solo mentre il sole è sullo schermo, con un passaggio morbido come un occhio che si adatta. Nessun effetto di notte o con il bloom disattivato.",
                        "Lens flare (%)",
                        "Luminosità dei lens flare (anelli e macchie colorate verso il sole): 100 % = valore del gioco, 0 % = disattivato, fino a 300 %. Agisce anche sui lens flare di altre mod.",
                        "Dimensione lens flare (%)",
                        "Dimensione degli elementi del lens flare: 100 % = valore del gioco, 25–300 %.",
                    };
                    break;
                case "ru":
                    t = new[]
                    {
                        "Ослепление солнцем (%)",
                        "Насколько сильно слепит изображение при взгляде на солнце: 100 % = значение игры, 0 % = без дополнительного ослепления, до 200 %. Уменьшает или усиливает свечение (bloom) и грязь на линзе только пока солнце в кадре, плавно, как адаптирующийся глаз. Ночью и при выключенном bloom не действует.",
                        "Блики линзы (%)",
                        "Яркость бликов линзы (цветные кольца и пятна в сторону солнца): 100 % = значение игры, 0 % = выкл., до 300 %. Действует и на блики других модов.",
                        "Размер бликов линзы (%)",
                        "Размер элементов бликов линзы: 100 % = значение игры, 25–300 %.",
                    };
                    break;
                case "pl":
                    t = new[]
                    {
                        "Oślepienie słońcem (%)",
                        "Jak mocno obraz oślepia przy patrzeniu w stronę słońca: 100 % = wartość gry, 0 % = bez dodatkowego oślepienia, do 200 %. Zmniejsza lub zwiększa bloom i zabrudzenie obiektywu tylko, gdy słońce jest w kadrze, płynnie jak adaptujące się oko. W nocy i przy wyłączonym bloom bez efektu.",
                        "Flara obiektywu (%)",
                        "Jasność flar obiektywu (kolorowe pierścienie i plamy w stronę słońca): 100 % = wartość gry, 0 % = wył., do 300 %. Działa też na flary innych modów.",
                        "Rozmiar flary obiektywu (%)",
                        "Rozmiar elementów flary obiektywu: 100 % = wartość gry, 25–300 %.",
                    };
                    break;
                case "pt-BR":
                    t = new[]
                    {
                        "Ofuscamento solar (%)",
                        "Quanto a imagem ofusca ao olhar para o sol: 100 % = valor do jogo, 0 % = sem ofuscamento adicional, até 200 %. Reduz ou aumenta o bloom e a sujeira da lente apenas enquanto o sol está na tela, com transição suave como um olho se adaptando. Sem efeito à noite ou com o bloom desligado.",
                        "Reflexo de lente (%)",
                        "Brilho dos reflexos de lente (anéis e manchas coloridas em direção ao sol): 100 % = valor do jogo, 0 % = desligado, até 300 %. Também afeta reflexos de outros mods.",
                        "Tamanho do reflexo de lente (%)",
                        "Tamanho dos elementos do reflexo de lente: 100 % = valor do jogo, 25–300 %.",
                    };
                    break;
                case "ja":
                    t = new[]
                    {
                        "太陽のまぶしさ (%)",
                        "太陽の方向を見たときのまぶしさ: 100 % = ゲームの値、0 % = 追加のまぶしさなし、最大 200 %。太陽が画面内にあるときだけブルームとレンズの汚れを弱めたり強めたりし、目が慣れるように滑らかに変化します。夜間やブルームがオフのときは効果がありません。",
                        "レンズフレア (%)",
                        "レンズフレア (太陽の方向に出る色付きのリングや光の点) の明るさ: 100 % = ゲームの値、0 % = オフ、最大 300 %。他の Mod のレンズフレアにも効きます。",
                        "レンズフレアのサイズ (%)",
                        "レンズフレアの要素の大きさ: 100 % = ゲームの値、25–300 %。",
                    };
                    break;
                case "ko":
                    t = new[]
                    {
                        "태양 눈부심 (%)",
                        "태양 쪽을 볼 때 화면이 눈부신 정도: 100 % = 게임 값, 0 % = 추가 눈부심 없음, 최대 200 %. 태양이 화면에 있을 때만 블룸과 렌즈 얼룩을 줄이거나 늘리며, 눈이 적응하듯 부드럽게 바뀝니다. 밤이나 블룸이 꺼져 있으면 효과가 없습니다.",
                        "렌즈 플레어 (%)",
                        "렌즈 플레어(태양 방향의 색 고리와 빛 점)의 밝기: 100 % = 게임 값, 0 % = 끔, 최대 300 %. 다른 모드의 렌즈 플레어에도 적용됩니다.",
                        "렌즈 플레어 크기 (%)",
                        "렌즈 플레어 요소의 크기: 100 % = 게임 값, 25–300 %.",
                    };
                    break;
                case "zh-HANS":
                    t = new[]
                    {
                        "太阳眩光 (%)",
                        "朝太阳方向看时画面的刺眼程度：100 % = 游戏值，0 % = 无额外眩光，最高 200 %。仅在太阳位于画面中时减弱或增强泛光和镜头污渍，并像眼睛适应一样平滑过渡。夜间或泛光关闭时无效。",
                        "镜头光晕 (%)",
                        "镜头光晕（朝太阳方向的彩色光环和光斑）的亮度：100 % = 游戏值，0 % = 关闭，最高 300 %。也作用于其他模组的镜头光晕。",
                        "镜头光晕大小 (%)",
                        "镜头光晕元素的大小：100 % = 游戏值，25–300 %。",
                    };
                    break;
                case "zh-HANT":
                    t = new[]
                    {
                        "太陽眩光 (%)",
                        "朝太陽方向看時畫面的刺眼程度：100 % = 遊戲值，0 % = 無額外眩光，最高 200 %。僅在太陽位於畫面中時減弱或增強泛光和鏡頭髒污，並像眼睛適應一樣平滑過渡。夜間或泛光關閉時無效。",
                        "鏡頭耀光 (%)",
                        "鏡頭耀光（朝太陽方向的彩色光環和光斑）的亮度：100 % = 遊戲值，0 % = 關閉，最高 300 %。也作用於其他模組的鏡頭耀光。",
                        "鏡頭耀光大小 (%)",
                        "鏡頭耀光元素的大小：100 % = 遊戲值，25–300 %。",
                    };
                    break;
                default:
                    t = new[]
                    {
                        "Sun glare (%)",
                        "How strongly the image glares when you look towards the sun: 100 % = game value, 0 % = no extra glare, up to 200 %. Lowers or raises bloom and lens dirt only while the sun is in view, with a smooth transition like an eye adapting. No effect at night or with Bloom off.",
                        "Lens flare (%)",
                        "Brightness of the lens flares (coloured rings and spots towards the sun): 100 % = game value, 0 % = off, up to 300 %. Also affects lens flares from other mods.",
                        "Lens flare size (%)",
                        "Size of the lens flare elements: 100 % = game value, 25–300 %.",
                    };
                    break;
            }
            const string prefix = "AdvancedGraphics.UI.Graphics.";
            var keys = new[] { "SunGlarePercent", "LensFlarePercent", "LensFlareSizePercent" };
            for (int i = 0; i < keys.Length; i++)
            {
                entries[prefix + keys[i]] = t[i * 2];
                entries[prefix + "Tip" + keys[i]] = t[1 + i * 2];
            }
        }
    }
}
