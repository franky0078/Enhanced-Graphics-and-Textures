using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        private void AddTireTrackEntries(Dictionary<string, string> entries)
        {
            string[] labels;
            switch (m_Language)
            {
                case "de":
                    labels = new[]
                    {
                        "Reifenspuren", "Verteilt Reifenspuren zufällig auf asphaltierten Fahrspuren. Die Positionen bleiben beim Bewegen der Kamera stabil.",
                        "Dichte auf Straßen", "Regelt, wie häufig Reifenspuren auf Straßenabschnitten erscheinen.",
                        "Kreuzungschance", "Gibt an, welcher Anteil der Kreuzungen Reifenspuren bekommen kann.",
                        "Max. Spuren je Kreuzung", "Begrenzt die Anzahl der Reifenspuren pro Kreuzung.",
                        "Spurdeckkraft", "Regelt die Sichtbarkeit der zusätzlichen Reifenspuren.",
                        "Fahrspuren an Kreuzungen", "Wählt gerade Fahrspuren, Abbiegekurven oder beide aus.",
                        "PNG-Ordner öffnen", "Bis zu acht PNGs mit transparentem Hintergrund und waagerechten Spuren ablegen. Maximal 1024 × 1024 Pixel je Datei.",
                        "Decals neu laden", "Lädt die eigenen PNGs erneut und mischt sie mit den eingebauten Varianten.",
                        "Beides", "Gerade", "Kurven", "Eigene Decals geladen",
                    };
                    break;
                case "es":
                    labels = new[]
                    {
                        "Huellas de neumáticos", "Distribuye huellas al azar por los carriles asfaltados. No cambian al mover la cámara.",
                        "Densidad en carreteras", "Controla la frecuencia de huellas en los tramos de carretera.",
                        "Probabilidad en cruces", "Porcentaje de cruces que pueden recibir huellas.",
                        "Máx. de huellas por cruce", "Limita el número de huellas por cruce.",
                        "Opacidad de las huellas", "Controla la visibilidad de las huellas adicionales.",
                        "Carriles en cruces", "Selecciona carriles rectos, giros o ambos.",
                        "Abrir carpeta PNG", "Añade hasta ocho PNG con fondo transparente con huellas horizontales. Máximo 1024 × 1024 píxeles por archivo.",
                        "Recargar huellas", "Recarga los PNG propios y los mezcla con las variantes incluidas.",
                        "Ambos", "Rectos", "Curvas", "Texturas propias cargadas",
                    };
                    break;
                case "fr":
                    labels = new[]
                    {
                        "Traces de pneus", "Répartit des traces au hasard sur les voies asphaltées. Leur position reste fixe quand la caméra bouge.",
                        "Densité sur route", "Règle la fréquence des traces sur les tronçons routiers.",
                        "Probabilité aux carrefours", "Part des carrefours pouvant recevoir des traces.",
                        "Max. de traces par carrefour", "Limite le nombre de traces à chaque carrefour.",
                        "Opacité des traces", "Règle la visibilité des traces supplémentaires.",
                        "Voies aux carrefours", "Sélectionne les voies droites, les virages ou les deux.",
                        "Ouvrir le dossier PNG", "Ajoutez jusqu’à huit PNG à fond transparent avec des traces horizontales. Maximum 1024 × 1024 pixels par fichier.",
                        "Recharger les traces", "Recharge les PNG personnalisés et les mélange aux variantes intégrées.",
                        "Les deux", "Droites", "Virages", "Textures personnalisées chargées",
                    };
                    break;
                case "it":
                    labels = new[]
                    {
                        "Tracce di pneumatici", "Distribuisce tracce casuali sulle corsie asfaltate. La posizione resta stabile quando si muove la telecamera.",
                        "Densità sulle strade", "Regola la frequenza delle tracce sui tratti stradali.",
                        "Probabilità agli incroci", "Percentuale di incroci che possono ricevere tracce.",
                        "Max tracce per incrocio", "Limita il numero di tracce per incrocio.",
                        "Opacità delle tracce", "Regola la visibilità delle tracce aggiuntive.",
                        "Corsie agli incroci", "Seleziona corsie diritte, curve di svolta o entrambe.",
                        "Apri cartella PNG", "Aggiungi fino a otto PNG con sfondo trasparente e tracce orizzontali. Massimo 1024 × 1024 pixel per file.",
                        "Ricarica tracce", "Ricarica i PNG personalizzati e li combina con le varianti incluse.",
                        "Entrambe", "Dritte", "Curve", "Texture personalizzate caricate",
                    };
                    break;
                case "pl":
                    labels = new[]
                    {
                        "Ślady opon", "Rozmieszcza losowo ślady na asfaltowych pasach. Pozycje pozostają stałe podczas ruchu kamery.",
                        "Gęstość na drogach", "Określa częstość śladów na odcinkach drogi.",
                        "Szansa na skrzyżowaniu", "Procent skrzyżowań, na których mogą pojawić się ślady.",
                        "Maks. śladów na skrzyżowaniu", "Ogranicza liczbę śladów na skrzyżowaniu.",
                        "Krycie śladów", "Reguluje widoczność dodatkowych śladów.",
                        "Pasy na skrzyżowaniach", "Wybiera pasy proste, skręty lub oba rodzaje.",
                        "Otwórz folder PNG", "Dodaj do ośmiu PNG z przezroczystym tłem i poziomymi śladami. Maksymalnie 1024 × 1024 piksele na plik.",
                        "Wczytaj ślady ponownie", "Wczytuje własne PNG i miesza je z wbudowanymi wariantami.",
                        "Oba", "Proste", "Łuki", "Wczytane własne tekstury",
                    };
                    break;
                case "ru":
                    labels = new[]
                    {
                        "Следы шин", "Случайно размещает следы на асфальтовых полосах. При движении камеры позиции сохраняются.",
                        "Плотность на дорогах", "Регулирует частоту следов на участках дороги.",
                        "Вероятность на перекрёстках", "Доля перекрёстков, на которых могут появляться следы.",
                        "Макс. следов на перекрёсток", "Ограничивает число следов на каждом перекрёстке.",
                        "Непрозрачность следов", "Регулирует видимость дополнительных следов.",
                        "Полосы на перекрёстках", "Выбирает прямые полосы, повороты или оба типа.",
                        "Открыть папку PNG", "Добавьте до восьми PNG с прозрачным фоном и горизонтальными следами. До 1024 × 1024 пикселей на файл.",
                        "Перезагрузить следы", "Перезагружает свои PNG и смешивает их со встроенными вариантами.",
                        "Оба типа", "Прямые", "Повороты", "Свои текстуры загружены",
                    };
                    break;
                case "pt-BR":
                    labels = new[]
                    {
                        "Marcas de pneus", "Distribui marcas aleatórias em faixas asfaltadas. As posições permanecem fixas ao mover a câmera.",
                        "Densidade nas vias", "Controla a frequência de marcas nos trechos de via.",
                        "Chance nos cruzamentos", "Percentual de cruzamentos que podem receber marcas.",
                        "Máx. de marcas por cruzamento", "Limita o número de marcas por cruzamento.",
                        "Opacidade das marcas", "Controla a visibilidade das marcas adicionais.",
                        "Faixas nos cruzamentos", "Seleciona faixas retas, curvas de conversão ou ambas.",
                        "Abrir pasta PNG", "Adicione até oito PNG com fundo transparente e marcas horizontais. Máximo de 1024 × 1024 pixels por arquivo.",
                        "Recarregar marcas", "Recarrega os PNG personalizados e os mistura às variantes incluídas.",
                        "Ambas", "Retas", "Curvas", "Texturas personalizadas carregadas",
                    };
                    break;
                case "ja":
                    labels = new[]
                    {
                        "タイヤ痕", "舗装された車線にタイヤ痕をランダムに配置します。カメラを動かしても位置は変わりません。",
                        "道路での密度", "道路区間にタイヤ痕が現れる頻度を設定します。",
                        "交差点での出現率", "タイヤ痕が現れる交差点の割合を設定します。",
                        "交差点ごとの最大数", "交差点ごとのタイヤ痕の数を制限します。",
                        "タイヤ痕の不透明度", "追加したタイヤ痕の見え方を調整します。",
                        "交差点の車線", "直進車線、曲がる車線、または両方を選びます。",
                        "PNG フォルダーを開く", "透明背景で横向きのタイヤ痕を描いた PNG を最大 8 枚入れます。各ファイルは最大 1024 × 1024 ピクセルです。",
                        "タイヤ痕を再読み込み", "カスタム PNG を再読み込みし、内蔵の種類と混ぜます。",
                        "両方", "直進", "カーブ", "読み込んだカスタム画像",
                    };
                    break;
                case "ko":
                    labels = new[]
                    {
                        "타이어 자국", "포장 차로에 타이어 자국을 무작위로 배치합니다. 카메라를 움직여도 위치가 유지됩니다.",
                        "도로 밀도", "도로 구간에 자국이 나타나는 빈도를 조절합니다.",
                        "교차로 확률", "타이어 자국이 생길 수 있는 교차로의 비율을 지정합니다.",
                        "교차로당 최대 자국 수", "교차로당 타이어 자국 수를 제한합니다.",
                        "자국 불투명도", "추가 타이어 자국의 선명도를 조절합니다.",
                        "교차로 차로 유형", "직진 차로, 회전 차로 또는 둘 다를 선택합니다.",
                        "PNG 폴더 열기", "투명한 배경에 가로 방향 자국이 있는 PNG를 최대 8개 추가하세요. 파일당 최대 1024 × 1024픽셀입니다.",
                        "자국 다시 불러오기", "사용자 PNG를 다시 불러와 기본 변형과 함께 사용합니다.",
                        "둘 다", "직진", "커브", "불러온 사용자 이미지",
                    };
                    break;
                case "zh-HANS":
                    labels = new[]
                    {
                        "轮胎印迹", "在铺装车道上随机布置轮胎印迹。移动镜头时位置保持不变。",
                        "道路密度", "控制轮胎印迹在道路路段出现的频率。",
                        "路口概率", "可出现轮胎印迹的路口比例。",
                        "每个路口的最大印迹数", "限制每个路口的轮胎印迹数量。",
                        "印迹不透明度", "控制额外轮胎印迹的可见程度。",
                        "路口车道类型", "选择直行车道、转弯车道或两者。",
                        "打开 PNG 文件夹", "最多可放入八张透明背景、印迹横向的 PNG。每张最大 1024 × 1024 像素。",
                        "重新加载印迹", "重新加载自定义 PNG，并与内置样式混合使用。",
                        "两者", "直行", "弯道", "已加载自定义贴花",
                    };
                    break;
                case "zh-HANT":
                    labels = new[]
                    {
                        "輪胎印痕", "在鋪面車道上隨機配置輪胎印痕。移動鏡頭時位置保持不變。",
                        "道路密度", "控制輪胎印痕在道路路段出現的頻率。",
                        "路口機率", "可出現輪胎印痕的路口比例。",
                        "每個路口的最大印痕數", "限制每個路口的輪胎印痕數量。",
                        "印痕不透明度", "控制額外輪胎印痕的可見程度。",
                        "路口車道類型", "選擇直行車道、轉彎車道或兩者。",
                        "開啟 PNG 資料夾", "最多可放入八張透明背景、印痕橫向的 PNG。每張最大 1024 × 1024 像素。",
                        "重新載入印痕", "重新載入自訂 PNG，並與內建樣式混合使用。",
                        "兩者", "直行", "彎道", "已載入自訂貼花",
                    };
                    break;
                default:
                    labels = new[]
                    {
                        "Tire tracks", "Scatters tire tracks along paved traffic lanes. Their positions stay fixed as the camera moves.",
                        "Road density", "Controls how often tracks appear along road segments.",
                        "Junction chance", "The share of junctions that can receive tire tracks.",
                        "Max. tracks per junction", "Caps the number of tire tracks at each junction.",
                        "Track opacity", "Controls how visible the additional tire tracks are.",
                        "Junction lane types", "Choose straight lanes, turning curves, or both.",
                        "Open PNG folder", "Add up to eight PNGs with transparent backgrounds and horizontal tracks. Up to 1024 × 1024 pixels per file.",
                        "Reload decals", "Reloads custom PNGs and mixes them with the built-in variants.",
                        "Both", "Straight", "Curves", "Custom decals loaded",
                    };
                    break;
            }

            const string ui = "AdvancedGraphics.UI.Graphics.";
            string[] options =
            {
                nameof(Setting.WearTireTracks), nameof(Setting.WearTireRoadDensity), nameof(Setting.WearTireJunctionChance),
                nameof(Setting.WearTireJunctionAmount), nameof(Setting.WearTireOpacity), nameof(Setting.WearTireJunctionMode),
                nameof(Setting.OpenTireTrackFolder), nameof(Setting.ReloadTireTracks)
            };
            for (int i = 0; i < options.Length; i++)
            {
                string key = options[i];
                entries[ui + key] = entries[m_Setting.GetOptionLabelLocaleID(key)] = labels[i * 2];
                entries[ui + "Tip" + key] = entries[m_Setting.GetOptionDescLocaleID(key)] = labels[i * 2 + 1];
            }

            string[] modes = { "TireBoth", "TireStraight", "TireCurved" };
            for (int i = 0; i < modes.Length; i++)
            {
                string name = labels[options.Length * 2 + i];
                entries[ui + modes[i]] = name;
                entries[m_Setting.GetEnumValueLocaleID((Setting.TireJunctionTracks)i)] = name;
            }
            entries[ui + "TireLoaded"] = labels[options.Length * 2 + modes.Length];
        }
    }
}
