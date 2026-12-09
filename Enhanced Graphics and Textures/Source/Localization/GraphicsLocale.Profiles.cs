using System.Collections.Generic;

namespace Advanced_Graphics
{
    public sealed partial class GraphicsLocale
    {
        private static readonly string[] s_ProfileKeys = {
            "Profiles", "NewProfile", "ProfileSelect", "ProfileNone", "ProfileUpdate", "ProfileDelete", "ProfileDeleteConfirm",
            "ProfileName", "ProfileSave", "ProfileLabel", "ProfileUnsaved", "ProfileHint",
            "ProfileMsg_loaded", "ProfileMsg_saved", "ProfileMsg_created", "ProfileMsg_deleted", "ProfileMsg_exists",
            "ProfileMsg_invalid", "ProfileMsg_missing", "ProfileMsg_failed", "ProfileMsg_none", "ProfileMsg_noProfile" };

        // {0} = profile name, inserted by the UI.
        private void AddTextureProfileEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de": t = new[] { "Profile", "Neues Profil", "Profil auswählen", "Kein Profil", "Profil aktualisieren", "Profil löschen", "Wirklich löschen?",
                    "Profilname", "Profil speichern", "Profil", "Ungespeicherte Änderungen",
                    "Ein Profil speichert alle Textur-, Oberflächen- und Fahrspureinstellungen und hat einen eigenen Texturordner; bei aktivem Profil öffnet „Ordner öffnen“ diesen Ordner. Grafik und Beleuchtung bleiben global.",
                    "Profil „{0}“ geladen.", "Profil „{0}“ gespeichert.", "Profil „{0}“ angelegt. Die eigenen Texturen wurden in seinen Texturordner kopiert.",
                    "Profil „{0}“ gelöscht (nach Profiles/_Deleted verschoben).", "Ein Profil „{0}“ gibt es bereits.",
                    "Ungültiger Name. Nicht erlaubt: < > : \" / \\ | ? * und ein Unterstrich am Anfang; höchstens 40 Zeichen.",
                    "Profil „{0}“ wurde nicht gefunden.", "Profil „{0}“ konnte nicht verarbeitet werden – Details im Log.",
                    "Kein Profil aktiv – die gemeinsamen Texturordner werden verwendet.", "Kein Profil ausgewählt." }; break;
                case "es": t = new[] { "Perfiles", "Nuevo perfil", "Seleccionar perfil", "Sin perfil", "Actualizar perfil", "Eliminar perfil", "¿Eliminar de verdad?",
                    "Nombre del perfil", "Guardar perfil", "Perfil", "Cambios sin guardar",
                    "Un perfil guarda todos los ajustes de texturas, superficies y desgaste vial y tiene su propia carpeta de texturas; con un perfil activo, «Abrir carpeta» abre esa carpeta. Los gráficos y la iluminación siguen siendo globales.",
                    "Perfil «{0}» cargado.", "Perfil «{0}» guardado.", "Perfil «{0}» creado. Tus texturas personalizadas se copiaron en su carpeta de texturas.",
                    "Perfil «{0}» eliminado (movido a Profiles/_Deleted).", "Ya existe un perfil «{0}».",
                    "Nombre no válido. No se permiten: < > : \" / \\ | ? * ni un guion bajo al principio; máximo 40 caracteres.",
                    "No se encontró el perfil «{0}».", "No se pudo procesar el perfil «{0}»; consulta el registro.",
                    "Ningún perfil activo: se usan las carpetas de texturas comunes.", "Ningún perfil seleccionado." }; break;
                case "fr": t = new[] { "Profils", "Nouveau profil", "Choisir un profil", "Aucun profil", "Mettre à jour le profil", "Supprimer le profil", "Vraiment supprimer ?",
                    "Nom du profil", "Enregistrer le profil", "Profil", "Modifications non enregistrées",
                    "Un profil enregistre tous les réglages de textures, de surfaces et d’usure routière et possède son propre dossier de textures ; avec un profil actif, « Ouvrir le dossier » ouvre ce dossier. Les graphismes et l’éclairage restent globaux.",
                    "Profil « {0} » chargé.", "Profil « {0} » enregistré.", "Profil « {0} » créé. Vos textures personnalisées ont été copiées dans son dossier de textures.",
                    "Profil « {0} » supprimé (déplacé vers Profiles/_Deleted).", "Un profil « {0} » existe déjà.",
                    "Nom non valide. Interdits : < > : \" / \\ | ? * et un tiret bas au début ; 40 caractères au maximum.",
                    "Profil « {0} » introuvable.", "Le profil « {0} » n’a pas pu être traité – voir le journal.",
                    "Aucun profil actif – les dossiers de textures communs sont utilisés.", "Aucun profil sélectionné." }; break;
                case "it": t = new[] { "Profili", "Nuovo profilo", "Seleziona profilo", "Nessun profilo", "Aggiorna profilo", "Elimina profilo", "Eliminare davvero?",
                    "Nome del profilo", "Salva profilo", "Profilo", "Modifiche non salvate",
                    "Un profilo salva tutte le impostazioni di texture, superfici e usura stradale e ha una propria cartella di texture; con un profilo attivo, «Apri cartella» apre quella cartella. Grafica e illuminazione restano globali.",
                    "Profilo «{0}» caricato.", "Profilo «{0}» salvato.", "Profilo «{0}» creato. Le tue texture personalizzate sono state copiate nella sua cartella di texture.",
                    "Profilo «{0}» eliminato (spostato in Profiles/_Deleted).", "Esiste già un profilo «{0}».",
                    "Nome non valido. Non sono ammessi: < > : \" / \\ | ? * né un trattino basso iniziale; massimo 40 caratteri.",
                    "Profilo «{0}» non trovato.", "Impossibile elaborare il profilo «{0}»; vedi il log.",
                    "Nessun profilo attivo: vengono usate le cartelle di texture comuni.", "Nessun profilo selezionato." }; break;
                case "pl": t = new[] { "Profile", "Nowy profil", "Wybierz profil", "Brak profilu", "Aktualizuj profil", "Usuń profil", "Na pewno usunąć?",
                    "Nazwa profilu", "Zapisz profil", "Profil", "Niezapisane zmiany",
                    "Profil zapisuje wszystkie ustawienia tekstur, nawierzchni i zużycia jezdni oraz ma własny folder tekstur; przy aktywnym profilu „Otwórz folder” otwiera ten folder. Grafika i oświetlenie pozostają globalne.",
                    "Wczytano profil „{0}”.", "Zapisano profil „{0}”.", "Utworzono profil „{0}”. Własne tekstury skopiowano do jego folderu tekstur.",
                    "Usunięto profil „{0}” (przeniesiono do Profiles/_Deleted).", "Profil „{0}” już istnieje.",
                    "Nieprawidłowa nazwa. Niedozwolone: < > : \" / \\ | ? * oraz podkreślnik na początku; maksymalnie 40 znaków.",
                    "Nie znaleziono profilu „{0}”.", "Nie można przetworzyć profilu „{0}” – szczegóły w logu.",
                    "Brak aktywnego profilu – używane są wspólne foldery tekstur.", "Nie wybrano profilu." }; break;
                case "ru": t = new[] { "Профили", "Новый профиль", "Выбрать профиль", "Без профиля", "Обновить профиль", "Удалить профиль", "Точно удалить?",
                    "Имя профиля", "Сохранить профиль", "Профиль", "Несохранённые изменения",
                    "Профиль хранит все настройки текстур, покрытий и износа дороги и имеет собственную папку текстур; при активном профиле «Открыть папку» открывает эту папку. Графика и освещение остаются общими.",
                    "Профиль «{0}» загружен.", "Профиль «{0}» сохранён.", "Профиль «{0}» создан. Ваши текстуры скопированы в его папку текстур.",
                    "Профиль «{0}» удалён (перемещён в Profiles/_Deleted).", "Профиль «{0}» уже существует.",
                    "Недопустимое имя. Нельзя использовать: < > : \" / \\ | ? * и подчёркивание в начале; не более 40 символов.",
                    "Профиль «{0}» не найден.", "Не удалось обработать профиль «{0}» — подробности в журнале.",
                    "Активного профиля нет — используются общие папки текстур.", "Профиль не выбран." }; break;
                case "pt-BR": t = new[] { "Perfis", "Novo perfil", "Selecionar perfil", "Sem perfil", "Atualizar perfil", "Excluir perfil", "Excluir mesmo?",
                    "Nome do perfil", "Salvar perfil", "Perfil", "Alterações não salvas",
                    "Um perfil salva todas as configurações de texturas, superfícies e desgaste viário e tem sua própria pasta de texturas; com um perfil ativo, \"Abrir pasta\" abre essa pasta. Gráficos e iluminação continuam globais.",
                    "Perfil \"{0}\" carregado.", "Perfil \"{0}\" salvo.", "Perfil \"{0}\" criado. Suas texturas personalizadas foram copiadas para a pasta de texturas dele.",
                    "Perfil \"{0}\" excluído (movido para Profiles/_Deleted).", "Já existe um perfil \"{0}\".",
                    "Nome inválido. Não são permitidos: < > : \" / \\ | ? * nem sublinhado no início; no máximo 40 caracteres.",
                    "Perfil \"{0}\" não encontrado.", "Não foi possível processar o perfil \"{0}\" – veja o log.",
                    "Nenhum perfil ativo – as pastas de texturas comuns são usadas.", "Nenhum perfil selecionado." }; break;
                case "ja": t = new[] { "プロファイル", "新規プロファイル", "プロファイルを選択", "プロファイルなし", "プロファイルを更新", "プロファイルを削除", "本当に削除しますか？",
                    "プロファイル名", "プロファイルを保存", "プロファイル", "未保存の変更",
                    "プロファイルには、すべてのテクスチャ・路面・路面摩耗の設定が保存され、専用のテクスチャフォルダーがあります。プロファイルが有効なとき「フォルダーを開く」はそのフォルダーを開きます。グラフィックと照明は共通のままです。",
                    "プロファイル「{0}」を読み込みました。", "プロファイル「{0}」を保存しました。", "プロファイル「{0}」を作成しました。カスタムテクスチャを専用のテクスチャフォルダーにコピーしました。",
                    "プロファイル「{0}」を削除しました（Profiles/_Deleted に移動）。", "プロファイル「{0}」は既に存在します。",
                    "無効な名前です。< > : \" / \\ | ? * と先頭のアンダースコアは使用できません。最大 40 文字です。",
                    "プロファイル「{0}」が見つかりません。", "プロファイル「{0}」を処理できませんでした。詳細はログを参照してください。",
                    "有効なプロファイルはありません。共通のテクスチャフォルダーを使用します。", "プロファイルが選択されていません。" }; break;
                case "ko": t = new[] { "프로필", "새 프로필", "프로필 선택", "프로필 없음", "프로필 업데이트", "프로필 삭제", "정말 삭제할까요?",
                    "프로필 이름", "프로필 저장", "프로필", "저장되지 않은 변경 사항",
                    "프로필에는 모든 텍스처, 노면 및 노면 마모 설정이 저장되며 전용 텍스처 폴더가 있습니다. 프로필이 활성화되면 \"폴더 열기\"가 이 폴더를 엽니다. 그래픽과 조명은 공통으로 유지됩니다.",
                    "프로필 \"{0}\"을(를) 불러왔습니다.", "프로필 \"{0}\"을(를) 저장했습니다.", "프로필 \"{0}\"을(를) 만들었습니다. 사용자 텍스처를 전용 텍스처 폴더로 복사했습니다.",
                    "프로필 \"{0}\"을(를) 삭제했습니다(Profiles/_Deleted로 이동).", "\"{0}\" 프로필이 이미 있습니다.",
                    "잘못된 이름입니다. < > : \" / \\ | ? * 및 맨 앞의 밑줄은 사용할 수 없습니다. 최대 40자입니다.",
                    "프로필 \"{0}\"을(를) 찾을 수 없습니다.", "프로필 \"{0}\"을(를) 처리할 수 없습니다. 자세한 내용은 로그를 확인하세요.",
                    "활성 프로필이 없습니다. 공통 텍스처 폴더를 사용합니다.", "선택된 프로필이 없습니다." }; break;
                case "zh-HANS": t = new[] { "配置文件", "新建配置文件", "选择配置文件", "无配置文件", "更新配置文件", "删除配置文件", "确定删除？",
                    "配置文件名称", "保存配置文件", "配置文件", "未保存的更改",
                    "配置文件会保存所有纹理、路面和路面磨损设置，并拥有独立的纹理文件夹；启用配置文件时，“打开文件夹”会打开该文件夹。图形和光照设置保持全局。",
                    "已加载配置文件“{0}”。", "已保存配置文件“{0}”。", "已创建配置文件“{0}”。自定义纹理已复制到其纹理文件夹。",
                    "已删除配置文件“{0}”（移至 Profiles/_Deleted）。", "配置文件“{0}”已存在。",
                    "名称无效。不允许使用 < > : \" / \\ | ? * 或以下划线开头；最多 40 个字符。",
                    "未找到配置文件“{0}”。", "无法处理配置文件“{0}”，详见日志。",
                    "未启用配置文件，使用共享纹理文件夹。", "未选择配置文件。" }; break;
                case "zh-HANT": t = new[] { "設定檔", "新增設定檔", "選擇設定檔", "無設定檔", "更新設定檔", "刪除設定檔", "確定刪除？",
                    "設定檔名稱", "儲存設定檔", "設定檔", "未儲存的變更",
                    "設定檔會儲存所有紋理、路面和路面磨損設定，並擁有獨立的紋理資料夾；啟用設定檔時，「開啟資料夾」會開啟該資料夾。圖形和光照設定維持全域。",
                    "已載入設定檔「{0}」。", "已儲存設定檔「{0}」。", "已建立設定檔「{0}」。自訂紋理已複製到其紋理資料夾。",
                    "已刪除設定檔「{0}」（移至 Profiles/_Deleted）。", "設定檔「{0}」已存在。",
                    "名稱無效。不允許使用 < > : \" / \\ | ? * 或以底線開頭；最多 40 個字元。",
                    "找不到設定檔「{0}」。", "無法處理設定檔「{0}」，詳情請見記錄。",
                    "未啟用設定檔，使用共用紋理資料夾。", "未選擇設定檔。" }; break;
                default: t = new[] { "Profiles", "New profile", "Select profile", "No profile", "Update profile", "Delete profile", "Really delete?",
                    "Profile name", "Save profile", "Profile", "Unsaved changes",
                    "A profile stores all texture, surface and road wear settings and has its own texture folder; with an active profile, “Open folder” opens that folder. Graphics and lighting stay global.",
                    "Profile “{0}” loaded.", "Profile “{0}” saved.", "Profile “{0}” created. Your custom textures were copied into its texture folder.",
                    "Profile “{0}” deleted (moved to Profiles/_Deleted).", "A profile named “{0}” already exists.",
                    "Invalid name. Not allowed: < > : \" / \\ | ? * and a leading underscore; at most 40 characters.",
                    "Profile “{0}” was not found.", "Profile “{0}” could not be processed – see the log for details.",
                    "No profile active – the shared texture folders are used.", "No profile selected." }; break;
            }
            for (int i = 0; i < s_ProfileKeys.Length; i++)
                entries["AdvancedGraphics.UI." + s_ProfileKeys[i]] = t[i];
            AddTextureProfileRevertEntries(entries);
        }

        private void AddTextureProfileRevertEntries(Dictionary<string, string> entries)
        {
            string[] t;
            switch (m_Language)
            {
                case "de": t = new[] { "Änderungen verwerfen und das gespeicherte Profil wieder laden", "Änderungen an „{0}“ verworfen." }; break;
                case "es": t = new[] { "Descartar cambios y volver a cargar el perfil guardado", "Cambios en «{0}» descartados." }; break;
                case "fr": t = new[] { "Annuler les modifications et recharger le profil enregistré", "Modifications de « {0} » annulées." }; break;
                case "it": t = new[] { "Annulla le modifiche e ricarica il profilo salvato", "Modifiche a «{0}» annullate." }; break;
                case "pl": t = new[] { "Odrzuć zmiany i wczytaj ponownie zapisany profil", "Odrzucono zmiany w „{0}”." }; break;
                case "ru": t = new[] { "Отменить изменения и снова загрузить сохранённый профиль", "Изменения в «{0}» отменены." }; break;
                case "pt-BR": t = new[] { "Descartar alterações e recarregar o perfil salvo", "Alterações em \"{0}\" descartadas." }; break;
                case "ja": t = new[] { "変更を破棄して保存済みのプロファイルを再読み込み", "「{0}」の変更を破棄しました。" }; break;
                case "ko": t = new[] { "변경 사항을 취소하고 저장된 프로필 다시 불러오기", "\"{0}\"의 변경 사항을 취소했습니다." }; break;
                case "zh-HANS": t = new[] { "放弃更改并重新加载已保存的配置文件", "已放弃对“{0}”的更改。" }; break;
                case "zh-HANT": t = new[] { "捨棄變更並重新載入已儲存的設定檔", "已捨棄對「{0}」的變更。" }; break;
                default: t = new[] { "Discard changes and reload the saved profile", "Changes to “{0}” discarded." }; break;
            }
            entries["AdvancedGraphics.UI.ProfileRevert"] = t[0];
            entries["AdvancedGraphics.UI.ProfileMsg_reverted"] = t[1];
        }
    }
}
