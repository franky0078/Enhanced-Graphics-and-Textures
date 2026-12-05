using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        private void AddJunctionStraightenEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de": t = new[] { "Kreuzungsecken begradigen", "Richtet die Plattenfugen in Kreuzungsecken dort aus, wo sie an die gerade Straße anschließen. 0 = wie bisher. Zuerst positive Werte probieren, negative biegen in die andere Richtung. Bereich -100 bis 100." }; break;
                case "es": t = new[] { "Enderezar esquinas de cruces", "Alinea las juntas de las losas en las esquinas de los cruces donde se unen con la calle recta. 0 = como antes. Prueba primero valores positivos; los negativos curvan en sentido contrario. Rango -100 a 100." }; break;
                case "fr": t = new[] { "Redresser les angles de carrefour", "Aligne les joints des dalles dans les angles de carrefour, là où ils rejoignent la route droite. 0 = comme avant. Essayez d’abord des valeurs positives ; les négatives courbent dans l’autre sens. Plage -100 à 100." }; break;
                case "it": t = new[] { "Raddrizza gli angoli degli incroci", "Allinea le fughe delle lastre negli angoli degli incroci dove si collegano alla strada dritta. 0 = come prima. Prova prima valori positivi; quelli negativi curvano nell’altra direzione. Intervallo da -100 a 100." }; break;
                case "pl": t = new[] { "Prostowanie narożników skrzyżowań", "Wyrównuje fugi płyt w narożnikach skrzyżowań tam, gdzie łączą się z prostą drogą. 0 = jak dotąd. Najpierw wypróbuj wartości dodatnie; ujemne wyginają w drugą stronę. Zakres od -100 do 100." }; break;
                case "ru": t = new[] { "Выпрямить углы перекрёстков", "Выравнивает швы плит в углах перекрёстков там, где они переходят в прямую дорогу. 0 = как раньше. Сначала попробуйте положительные значения; отрицательные изгибают в другую сторону. Диапазон от -100 до 100." }; break;
                case "pt-BR": t = new[] { "Endireitar cantos de cruzamentos", "Alinha as juntas das placas nos cantos dos cruzamentos onde encontram a rua reta. 0 = como antes. Experimente primeiro valores positivos; os negativos curvam para o outro lado. Intervalo de -100 a 100." }; break;
                case "ja": t = new[] { "交差点の角をまっすぐにする", "交差点の角で直線道路とつながる部分の敷石の目地を整えます。0 = 従来どおり。まず正の値を試してください。負の値は逆方向に曲げます。範囲 -100～100。" }; break;
                case "ko": t = new[] { "교차로 모서리 곧게 펴기", "교차로 모서리에서 직선 도로와 이어지는 부분의 보도 블록 줄눈을 정렬합니다. 0 = 기존과 동일. 먼저 양수 값을 시도하세요. 음수 값은 반대 방향으로 휩니다. 범위 -100~100." }; break;
                case "zh-HANS": t = new[] { "拉直路口转角", "在路口转角与直路相接处对齐铺板接缝。0 = 与之前相同。请先尝试正值；负值向另一方向弯曲。范围 -100 到 100。" }; break;
                case "zh-HANT": t = new[] { "拉直路口轉角", "在路口轉角與直路相接處對齊鋪板接縫。0 = 與之前相同。請先嘗試正值；負值向另一方向彎曲。範圍 -100 到 100。" }; break;
                default: t = new[] { "Straighten junction corners", "Aligns the slab joints in junction corners where they meet the straight road. 0 = as before. Try positive values first; negative values bend the other way. Range -100 to 100." }; break;
            }
            entries["AdvancedGraphics.UI.JunctionStraighten"] = t[0];
            entries["AdvancedGraphics.UI.TipJunctionStraighten"] = t[1];
        }

        private void AddSidewalkCrackToggleEntries(Dictionary<string, string> entries)
        {
            string t;
            switch (m_Language)
            {
                case "de": t = "Risse anzeigen"; break;
                case "es": t = "Mostrar grietas"; break;
                case "fr": t = "Afficher les fissures"; break;
                case "it": t = "Mostra crepe"; break;
                case "pl": t = "Pokaż pęknięcia"; break;
                case "ru": t = "Показывать трещины"; break;
                case "pt-BR": t = "Mostrar rachaduras"; break;
                case "ja": t = "ひび割れを表示"; break;
                case "ko": t = "균열 표시"; break;
                case "zh-HANS": t = "显示裂缝"; break;
                case "zh-HANT": t = "顯示裂縫"; break;
                default: t = "Show cracks"; break;
            }
            entries["AdvancedGraphics.UI.SidewalkCracksEnabled"] = t;
        }
    }
}
