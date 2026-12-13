using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        // Ballast cavity shading above 200 % and the finer UV scale of an own crossing texture.
        private void AddRailDepthEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de": t = new[] { "Über 200 % werden zusätzlich die Fugen zwischen den Steinen abgedunkelt, dadurch wirkt der Schotter tiefer.", "Größe des Bahnübergang-Musters. Eigene Textur: 100 = Standardgröße, feiner abgestuft (100 entspricht den früheren 10). Höhere Werte vergrößern das Muster." }; break;
                case "es": t = new[] { "Por encima de 200 % se oscurecen además los huecos entre las piedras, para que el balasto parezca más profundo.", "Tamaño del patrón del paso a nivel. Textura propia: 100 = tamaño estándar, con pasos más finos (100 equivale al antiguo 10). Valores mayores amplían el patrón." }; break;
                case "fr": t = new[] { "Au-delà de 200 %, les interstices entre les pierres sont en plus assombris pour donner plus de profondeur au ballast.", "Taille du motif du passage à niveau. Texture personnelle : 100 = taille standard, réglage plus fin (100 correspond aux anciens 10). Les valeurs élevées agrandissent le motif." }; break;
                case "it": t = new[] { "Sopra 200 % vengono inoltre scuriti gli spazi tra i sassi, così il pietrisco appare più profondo.", "Dimensione del motivo del passaggio a livello. Texture propria: 100 = dimensione standard, a passi più fini (100 corrisponde al precedente 10). Valori maggiori ingrandiscono il motivo." }; break;
                case "pl": t = new[] { "Powyżej 200 % dodatkowo przyciemniane są szczeliny między kamieniami, dzięki czemu tłuczeń wygląda na głębszy.", "Rozmiar wzoru przejazdu kolejowego. Własna tekstura: 100 = rozmiar standardowy, drobniejsze kroki (100 odpowiada dawnym 10). Większe wartości powiększają wzór." }; break;
                case "ru": t = new[] { "Выше 200 % дополнительно затемняются промежутки между камнями, и балласт выглядит глубже.", "Размер рисунка переезда. Своя текстура: 100 = стандартный размер, более мелкие шаги (100 соответствует прежним 10). Большие значения увеличивают рисунок." }; break;
                case "pt-BR": t = new[] { "Acima de 200 % os vãos entre as pedras também são escurecidos, para o lastro parecer mais profundo.", "Tamanho do padrão da passagem de nível. Textura própria: 100 = tamanho padrão, com passos mais finos (100 equivale ao antigo 10). Valores maiores ampliam o padrão." }; break;
                case "ja": t = new[] { "200 % を超えると石の間のすき間も暗くなり、バラストがより深く見えます。", "踏切の模様の大きさです。独自テクスチャ：100 = 標準サイズで、より細かく調整できます（100 が以前の 10 に相当）。値を大きくすると模様が大きくなります。" }; break;
                case "ko": t = new[] { "200 %를 넘으면 돌 사이의 틈도 어두워져 자갈이 더 깊어 보입니다.", "건널목 패턴의 크기입니다. 사용자 텍스처: 100 = 기본 크기이며 더 세밀하게 조절됩니다(100이 이전의 10에 해당). 값이 클수록 패턴이 커집니다." }; break;
                case "zh-HANS": t = new[] { "超过 200 % 时还会加深石子之间的缝隙，使道砟看起来更有深度。", "道口图案的大小。自定义纹理：100 = 标准大小，调节更细（100 相当于以前的 10）。数值越大图案越大。" }; break;
                case "zh-HANT": t = new[] { "超過 200 % 時還會加深石子之間的縫隙，使道碴看起來更有深度。", "平交道圖案的大小。自訂紋理：100 = 標準大小，調整更細（100 相當於以前的 10）。數值越大圖案越大。" }; break;
                default: t = new[] { "Above 200 % the gaps between the stones are darkened as well, so the ballast looks deeper.", "Size of the crossing pattern. Own texture: 100 = standard size, in finer steps (100 equals the former 10). Higher values enlarge the pattern." }; break;
            }
            const string tip = "AdvancedGraphics.UI.RailGravelTipDepth";
            string desc = m_Setting.GetOptionDescLocaleID(nameof(Setting.RailGravelDepthStrengthPercent));
            if (entries.TryGetValue(tip, out var depthTip)) entries[tip] = depthTip + " " + t[0];
            if (entries.TryGetValue(desc, out var depthDesc)) entries[desc] = depthDesc + " " + t[0];
            entries["AdvancedGraphics.UI.TipCrossingUv"] = t[1];
        }
    }
}
