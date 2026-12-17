using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        // Harbor curb section in the curb tab, all 12 languages.
        private void AddHarborCurbEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de": t = new[] { "Hafen-Bordsteine", "Wie normale Bordsteine", "Eigene Einstellungen", "Wie normale Bordsteine: übernimmt die Einstellungen oben.", "Farbe Hafen-Bordstein", "Curb_BaseColor.png und optional Curb_Normal.png im Ordner HarborSidewalk/Curb. Ohne gültige Farbtextur bleibt der Original-Bordstein.", "Hafen-Bordsteine zurücksetzen" }; break;
                case "es": t = new[] { "Bordillos portuarios", "Como los demás bordillos", "Ajustes propios", "Como los demás bordillos: usa los ajustes de arriba.", "Color del bordillo portuario", "Curb_BaseColor.png y Curb_Normal.png opcional en la carpeta HarborSidewalk/Curb. Sin una textura de color válida se usa el bordillo original.", "Restablecer bordillos portuarios" }; break;
                case "fr": t = new[] { "Bordures portuaires", "Comme les autres bordures", "Réglages personnels", "Comme les autres bordures : reprend les réglages ci-dessus.", "Couleur de bordure portuaire", "Curb_BaseColor.png et Curb_Normal.png facultative dans le dossier HarborSidewalk/Curb. Sans texture de couleur valide, la bordure d’origine reste.", "Réinitialiser les bordures portuaires" }; break;
                case "it": t = new[] { "Cordoli portuali", "Come gli altri cordoli", "Impostazioni proprie", "Come gli altri cordoli: usa le impostazioni sopra.", "Colore cordolo portuale", "Curb_BaseColor.png e Curb_Normal.png facoltativa nella cartella HarborSidewalk/Curb. Senza una texture colore valida resta il cordolo originale.", "Ripristina cordoli portuali" }; break;
                case "ja": t = new[] { "港湾の縁石", "他の縁石と同じ", "個別設定", "他の縁石と同じ: 上の設定を使用します。", "港湾縁石の色", "HarborSidewalk/Curb フォルダに Curb_BaseColor.png と任意の Curb_Normal.png を置きます。有効なカラーテクスチャがない場合は元の縁石を使用します。", "港湾の縁石をリセット" }; break;
                case "ko": t = new[] { "항만 연석", "다른 연석과 동일", "개별 설정", "다른 연석과 동일: 위의 설정을 사용합니다.", "항만 연석 색상", "HarborSidewalk/Curb 폴더의 Curb_BaseColor.png와 선택 사항인 Curb_Normal.png. 유효한 색상 텍스처가 없으면 원래 연석을 사용합니다.", "항만 연석 초기화" }; break;
                case "pl": t = new[] { "Krawężniki portowe", "Jak inne krawężniki", "Własne ustawienia", "Jak inne krawężniki: używa ustawień powyżej.", "Kolor krawężnika portowego", "Curb_BaseColor.png i opcjonalny Curb_Normal.png w folderze HarborSidewalk/Curb. Bez poprawnej tekstury koloru zostaje oryginalny krawężnik.", "Resetuj krawężniki portowe" }; break;
                case "pt-BR": t = new[] { "Meios-fios portuários", "Como os outros meios-fios", "Configurações próprias", "Como os outros meios-fios: usa as configurações acima.", "Cor do meio-fio portuário", "Curb_BaseColor.png e Curb_Normal.png opcional na pasta HarborSidewalk/Curb. Sem uma textura de cor válida, o meio-fio original é usado.", "Redefinir meios-fios portuários" }; break;
                case "ru": t = new[] { "Портовые бордюры", "Как другие бордюры", "Свои настройки", "Как другие бордюры: используются настройки выше.", "Цвет портового бордюра", "Curb_BaseColor.png и необязательный Curb_Normal.png в папке HarborSidewalk/Curb. Без корректной цветовой текстуры остаётся исходный бордюр.", "Сбросить портовые бордюры" }; break;
                case "zh-HANS": t = new[] { "港口路缘石", "与其他路缘石相同", "自定义设置", "与其他路缘石相同:使用上方的设置。", "港口路缘石颜色", "将 Curb_BaseColor.png 和可选的 Curb_Normal.png 放在 HarborSidewalk/Curb 文件夹中。没有有效的颜色纹理时使用原始路缘石。", "重置港口路缘石" }; break;
                case "zh-HANT": t = new[] { "港口路緣石", "與其他路緣石相同", "自訂設定", "與其他路緣石相同:使用上方的設定。", "港口路緣石顏色", "將 Curb_BaseColor.png 和可選的 Curb_Normal.png 放在 HarborSidewalk/Curb 資料夾中。沒有有效的顏色紋理時使用原始路緣石。", "重設港口路緣石" }; break;
                default: t = new[] { "Harbor curbs", "Like other curbs", "Custom settings", "Like other curbs: uses the settings above.", "Harbor curb colour", "Curb_BaseColor.png and optional Curb_Normal.png in the HarborSidewalk/Curb folder. Without a valid color texture, the original curb is used.", "Reset harbor curbs" }; break;
            }
            string[] keys = { "HarborCurbTitle", "HarborCurbSame", "HarborCurbOwn", "HarborCurbHint", "HarborCurbColor", "HarborCurbFiles", "ResetHarborCurb" };
            for (int i = 0; i < keys.Length; i++) entries["AdvancedGraphics.UI." + keys[i]] = t[i];
        }
    }
}
