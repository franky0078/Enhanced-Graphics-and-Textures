using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        // Graphics window: shadow resolution at low sun (all languages).
        private void AddLowSunEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de":
                    t = new[]
                    {
                        "Schattenauflösung bei tiefer Sonne",
                        "Verkleinert die Schattenkarte der Sonne, solange die Sonne tief steht oder untergegangen ist: 0 = aus, 512–4096. Lange Schatten kosten morgens und abends viel GPU-Leistung. Wirkt nur, wenn der Wert unter der normalen Schattenauflösung liegt. Jeder Wechsel kann einmal kurz ruckeln.",
                        "Tiefe Sonne bis (°)",
                        "Bis zu dieser Sonnenhöhe gilt die kleinere Schattenauflösung: 5–60°, Standard 20°. 3° darüber wird zurückgeschaltet.",
                        "Sonnenhöhe",
                    };
                    break;
                case "es":
                    t = new[]
                    {
                        "Resolución de sombras con sol bajo",
                        "Reduce el mapa de sombras del sol mientras el sol está bajo o se ha puesto: 0 = desactivado, 512–4096. Las sombras largas consumen mucha GPU por la mañana y por la tarde. Solo actúa si el valor es menor que la resolución de sombras normal. Cada cambio puede causar un breve tirón.",
                        "Sol bajo hasta (°)",
                        "Hasta esta altura del sol se usa la resolución reducida: 5–60°, valor predeterminado 20°. Se vuelve a la normal 3° por encima.",
                        "Altura del sol",
                    };
                    break;
                case "fr":
                    t = new[]
                    {
                        "Résolution des ombres, soleil bas",
                        "Réduit la carte d’ombres du soleil tant que le soleil est bas ou couché : 0 = désactivé, 512–4096. Les longues ombres coûtent beaucoup de GPU le matin et le soir. N’agit que si la valeur est inférieure à la résolution normale des ombres. Chaque changement peut provoquer une brève saccade.",
                        "Soleil bas jusqu’à (°)",
                        "Jusqu’à cette hauteur du soleil, la résolution réduite s’applique : 5–60°, 20° par défaut. Retour à la normale 3° au-dessus.",
                        "Hauteur du soleil",
                    };
                    break;
                case "it":
                    t = new[]
                    {
                        "Risoluzione ombre con sole basso",
                        "Riduce la mappa delle ombre del sole finché il sole è basso o tramontato: 0 = disattivato, 512–4096. Le ombre lunghe richiedono molta GPU al mattino e alla sera. Agisce solo se il valore è inferiore alla normale risoluzione delle ombre. Ogni cambio può causare un breve scatto.",
                        "Sole basso fino a (°)",
                        "Fino a questa altezza del sole vale la risoluzione ridotta: 5–60°, predefinito 20°. Si torna alla normale 3° più in alto.",
                        "Altezza del sole",
                    };
                    break;
                case "ru":
                    t = new[]
                    {
                        "Разрешение теней при низком солнце",
                        "Уменьшает карту теней солнца, пока солнце низко или зашло: 0 = выкл., 512–4096. Длинные тени утром и вечером сильно нагружают GPU. Действует, только если значение меньше обычного разрешения теней. Каждое переключение может вызвать короткий рывок.",
                        "Низкое солнце до (°)",
                        "До этой высоты солнца действует уменьшенное разрешение: 5–60°, по умолчанию 20°. Обратное переключение на 3° выше.",
                        "Высота солнца",
                    };
                    break;
                case "pl":
                    t = new[]
                    {
                        "Rozdzielczość cieni przy niskim słońcu",
                        "Zmniejsza mapę cieni słońca, gdy słońce jest nisko lub zaszło: 0 = wył., 512–4096. Długie cienie rano i wieczorem mocno obciążają GPU. Działa tylko, gdy wartość jest mniejsza od zwykłej rozdzielczości cieni. Każde przełączenie może spowodować krótkie przycięcie.",
                        "Niskie słońce do (°)",
                        "Do tej wysokości słońca obowiązuje mniejsza rozdzielczość: 5–60°, domyślnie 20°. Powrót następuje 3° wyżej.",
                        "Wysokość słońca",
                    };
                    break;
                case "pt-BR":
                    t = new[]
                    {
                        "Resolução de sombras com sol baixo",
                        "Reduz o mapa de sombras do sol enquanto o sol está baixo ou já se pôs: 0 = desligado, 512–4096. Sombras longas exigem muito da GPU de manhã e no fim da tarde. Só atua se o valor for menor que a resolução normal das sombras. Cada troca pode causar uma breve travada.",
                        "Sol baixo até (°)",
                        "Até esta altura do sol vale a resolução reduzida: 5–60°, padrão 20°. Volta ao normal 3° acima.",
                        "Altura do sol",
                    };
                    break;
                case "ja":
                    t = new[]
                    {
                        "太陽が低いときの影の解像度",
                        "太陽が低い間や沈んでいる間、太陽のシャドウマップを小さくします: 0 = オフ、512–4096。朝夕の長い影はGPUに大きな負荷をかけます。通常の影の解像度より小さい値のときだけ有効です。切り替え時に一瞬カクつくことがあります。",
                        "低い太陽の上限 (°)",
                        "この太陽高度まで低い解像度を使います: 5–60°、既定値 20°。3° 高くなると元に戻ります。",
                        "太陽の高度",
                    };
                    break;
                case "ko":
                    t = new[]
                    {
                        "태양이 낮을 때 그림자 해상도",
                        "태양이 낮거나 진 동안 태양 그림자 맵을 줄입니다: 0 = 끔, 512–4096. 아침과 저녁의 긴 그림자는 GPU 부하가 큽니다. 일반 그림자 해상도보다 작은 값일 때만 적용됩니다. 전환할 때마다 잠깐 끊길 수 있습니다.",
                        "낮은 태양 기준 (°)",
                        "이 태양 고도까지 낮은 해상도를 사용합니다: 5–60°, 기본값 20°. 3° 더 높아지면 원래대로 돌아갑니다.",
                        "태양 고도",
                    };
                    break;
                case "zh-HANS":
                    t = new[]
                    {
                        "低太阳时的阴影分辨率",
                        "太阳较低或已落山时缩小太阳阴影贴图:0 = 关闭,512–4096。早晚的长阴影会大量占用 GPU。仅当数值低于正常阴影分辨率时生效。每次切换可能会短暂卡顿。",
                        "低太阳上限 (°)",
                        "太阳高度不超过此值时使用较低分辨率:5–60°,默认 20°。高出 3° 后恢复。",
                        "太阳高度",
                    };
                    break;
                case "zh-HANT":
                    t = new[]
                    {
                        "低太陽時的陰影解析度",
                        "太陽較低或已落下時縮小太陽陰影貼圖:0 = 關閉,512–4096。早晚的長陰影會大量占用 GPU。僅當數值低於正常陰影解析度時生效。每次切換可能會短暫卡頓。",
                        "低太陽上限 (°)",
                        "太陽高度不超過此值時使用較低解析度:5–60°,預設 20°。高出 3° 後恢復。",
                        "太陽高度",
                    };
                    break;
                default:
                    t = new[]
                    {
                        "Shadow resolution at low sun",
                        "Shrinks the sun's shadow map while the sun is low or down: 0 = off, 512–4096. Long shadows cost a lot of GPU time in the morning and evening. Only takes effect below the normal shadow resolution. Each switch can cause one short hitch.",
                        "Low sun up to (°)",
                        "The smaller shadow resolution applies up to this sun height: 5–60°, default 20°. It switches back 3° above.",
                        "Sun height",
                    };
                    break;
            }
            const string prefix = "AdvancedGraphics.UI.Graphics.";
            entries[prefix + "LowSunShadowResolution"] = t[0];
            entries[prefix + "TipLowSunShadowResolution"] = t[1];
            entries[prefix + "LowSunAngle"] = t[2];
            entries[prefix + "TipLowSunAngle"] = t[3];
            entries[prefix + "SunHeight"] = t[4];
        }
    }
}
