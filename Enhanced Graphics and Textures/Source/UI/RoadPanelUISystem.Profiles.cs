using System;
using System.Text;
using Colossal.UI.Binding;

namespace Advanced_Graphics
{
    // Texture profile bar of the texture editor: select, update, delete and create profiles.
    public partial class RoadPanelUISystem
    {
        private string m_ProfileState = "{}";
        private bool m_ProfileStateDirty = true;
        private float m_ProfileStateAt;
        private int m_SavedProfileSignature, m_ProfileMessageId;
        private string m_ProfileMessage = "", m_ProfileMessageName = "";
        private bool m_ProfileSignatureKnown;
        private System.Collections.Generic.List<string> m_ProfileNames;
        private float m_ProfileNamesAt;
        // The unsaved-changes check reads all profile settings, so it runs at most twice per second; the folder list every 5 s.
        private const float ProfileStateInterval = 0.5f, ProfileListInterval = 5f;

        private void CreateProfileBindings()
        {
            AddUpdateBinding(new GetterValueBinding<string>(Group, "textureProfiles", ProfileState));
            AddTrigger("loadTextureProfile", name => LoadProfile(name, "loaded"));
            AddTrigger("revertTextureProfile", _ => LoadProfile(Mod.ActiveSetting?.ActiveTextureProfile, "reverted"));
            AddTrigger("saveTextureProfile", _ => SaveProfile());
            AddTrigger("createTextureProfile", CreateProfile);
            AddTrigger("deleteTextureProfile", DeleteProfile);
        }

        private string ProfileState()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (!m_ProfileStateDirty && now < m_ProfileStateAt) return m_ProfileState;
            m_ProfileStateDirty = false;
            m_ProfileStateAt = now + ProfileStateInterval;
            var s = Mod.ActiveSetting;
            string active = s?.ActiveTextureProfile ?? "";
            bool listDue = m_ProfileNames == null || now >= m_ProfileNamesAt;
            if (listDue)
            {
                m_ProfileNames = TextureProfileStore.List();
                m_ProfileNamesAt = now + ProfileListInterval;
            }
            if (listDue && active.Length > 0 && !TextureProfileStore.Exists(active))
            {
                // The profile folder was removed outside the game.
                s.ActiveTextureProfile = active = "";
                m_ProfileSignatureKnown = false;
                QueueProfileSave();
            }
            bool dirty = false;
            if (s != null && active.Length > 0)
            {
                int signature = s.TextureProfileSignature();
                if (!m_ProfileSignatureKnown)
                {
                    // After a restart the settings file still matches the profile unless the profile file says otherwise.
                    m_SavedProfileSignature = ProfileFileSignature(s, active, signature);
                    m_ProfileSignatureKnown = true;
                }
                dirty = signature != m_SavedProfileSignature;
            }
            var json = new StringBuilder(256);
            json.Append("{\"active\":").Append(Quote(active)).Append(",\"dirty\":").Append(dirty ? "true" : "false").Append(",\"names\":[");
            var names = m_ProfileNames;
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0) json.Append(',');
                json.Append(Quote(names[i]));
            }
            json.Append("],\"message\":").Append(Quote(m_ProfileMessage)).Append(",\"messageName\":").Append(Quote(m_ProfileMessageName))
                .Append(",\"messageId\":").Append(m_ProfileMessageId).Append('}');
            return m_ProfileState = json.ToString();
        }

        // Compares the live settings with the profile file without changing anything.
        private static int ProfileFileSignature(Setting s, string name, int current)
        {
            if (TextureProfileStore.Load(name, out var saved) != TextureProfileStore.Result.Ok) return current;
            var live = s.CaptureTextureProfile();
            foreach (var pair in live)
                if (!pair.Key.EndsWith("ModeProfiles", StringComparison.Ordinal) && saved.TryGetValue(pair.Key, out string value) && value != pair.Value) return current ^ 0x5bd1e995;
            return current;
        }

        private void LoadProfile(string name, string message)
        {
            var s = Mod.ActiveSetting;
            if (s == null) return;
            name = name ?? "";
            if (name.Length == 0)
            {
                if (message == "reverted") return;
                string previousRoot = TextureStorage.Root;
                s.ActiveTextureProfile = "";
                ReloadProfileTextures(s, previousRoot);
                SetProfileMessage("none", "");
                QueueProfileSave();
                return;
            }
            var result = TextureProfileStore.Load(name, out var values);
            if (result != TextureProfileStore.Result.Ok)
            {
                SetProfileMessage(result == TextureProfileStore.Result.Missing ? "missing" : "failed", name);
                return;
            }
            string oldRoot = TextureStorage.Root;
            s.ActiveTextureProfile = name;
            int applied = s.ApplyTextureProfile(values);
            ReloadProfileTextures(s, oldRoot);
            m_SavedProfileSignature = s.TextureProfileSignature();
            m_ProfileSignatureKnown = true;
            Mod.log.Info("Texture profile " + name + " loaded: " + applied + " values.");
            SetProfileMessage(message, name);
            QueueProfileSave();
        }

        private void SaveProfile()
        {
            var s = Mod.ActiveSetting;
            if (s == null) return;
            string name = s.ActiveTextureProfile;
            if (name.Length == 0)
            {
                SetProfileMessage("noProfile", "");
                return;
            }
            var result = TextureProfileStore.Save(name, s.CaptureTextureProfile());
            if (result == TextureProfileStore.Result.Ok)
            {
                m_SavedProfileSignature = s.TextureProfileSignature();
                m_ProfileSignatureKnown = true;
            }
            SetProfileMessage(result == TextureProfileStore.Result.Ok ? "saved" : "failed", name);
            QueueProfileSave();
        }

        private void CreateProfile(string request)
        {
            var s = Mod.ActiveSetting;
            if (s == null) return;
            string name = TextureProfileStore.CleanName(request);
            var result = TextureProfileStore.Create(request, s.CaptureTextureProfile());
            switch (result)
            {
                case TextureProfileStore.Result.Ok:
                    // The copied textures are identical, so nothing has to be reloaded.
                    s.ActiveTextureProfile = name;
                    m_SavedProfileSignature = s.TextureProfileSignature();
                    m_ProfileSignatureKnown = true;
                    SetProfileMessage("created", name);
                    QueueProfileSave();
                    break;
                case TextureProfileStore.Result.Exists: SetProfileMessage("exists", name); break;
                case TextureProfileStore.Result.InvalidName: SetProfileMessage("invalid", request ?? ""); break;
                default: SetProfileMessage("failed", name ?? ""); break;
            }
        }

        private void DeleteProfile(string name)
        {
            var s = Mod.ActiveSetting;
            if (s == null || string.IsNullOrEmpty(name)) return;
            var result = TextureProfileStore.Delete(name, out string movedTextures);
            if (result != TextureProfileStore.Result.Ok)
            {
                SetProfileMessage(result == TextureProfileStore.Result.Missing ? "missing" : "failed", name);
                return;
            }
            if (s.ActiveTextureProfile == name)
            {
                s.ActiveTextureProfile = "";
                ReloadProfileTextures(s, movedTextures);
            }
            m_ProfileSignatureKnown = false;
            SetProfileMessage("deleted", name);
            QueueProfileSave();
        }

        // Another texture folder is in use: reload only surfaces whose files differ (null = reload all).
        private static void ReloadProfileTextures(Setting s, string oldRoot)
        {
            string newRoot = TextureStorage.Root;
            if (oldRoot == newRoot) return;
            var changed = oldRoot != null ? TextureProfileStore.ChangedFolders(oldRoot, newRoot) : null;
            bool Changed(params string[] folders)
            {
                if (changed == null) return true;
                foreach (string folder in folders) if (changed.Contains(folder)) return true;
                return false;
            }
            string road = "Road", curb = System.IO.Path.Combine("Sidewalk", "Curb");
            if (Changed(road, System.IO.Path.Combine(road, "Cracks"))) Mod.RoadAsphalt?.ReloadCustomTexture();
            if (Changed(System.IO.Path.Combine(road, "TireTracks"))) Mod.RoadTireTracks?.Reload();
            if (Changed("Sidewalk")) Mod.Sidewalk?.ReloadCustomTexture();
            if (Changed(curb)) CurbTexture.Configure(s.CurbMode, s.TexturesEnabled ? s : null, true);
            if (Changed("AlleySidewalk")) Mod.AlleySidewalk?.ReloadCustomTexture();
            if (Changed("Footpath")) Mod.Footpath?.ReloadCustomTexture();
            if (Changed("Harbor")) Mod.Harbor?.ReloadCustomTexture();
            if (Changed("HarborSidewalk")) Mod.HarborSidewalk?.ReloadCustomTexture();
            if (Changed(System.IO.Path.Combine("HarborSidewalk", "Curb"))) CurbTexture.ConfigureHarbor(s.TexturesEnabled ? s : null, true);
            if (Changed("Grass")) Mod.Grass?.ReloadCustomTexture();
            if (Changed("Gravel")) Mod.RoadGravel?.ReloadCustomTexture();
            if (Changed("GravelSidewalk")) Mod.GravelShoulderSurface?.ReloadCustomTexture();
            if (Changed("Rail")) Mod.RailGravel?.ReloadCustomTexture();
            if (Changed(System.IO.Path.Combine("Rail", "Crossing"))) Mod.RailCrossingSurface?.ReloadCustomTexture();
            Mod.log.Info("Texture folder switched: " + (changed == null ? "all" : changed.Count == 0 ? "no" : string.Join(", ", changed)) + " folders reloaded.");
        }

        private void SetProfileMessage(string message, string name)
        {
            m_ProfileNames = null;
            m_ProfileMessage = message;
            m_ProfileMessageName = name ?? "";
            m_ProfileMessageId++;
            m_ProfileStateDirty = true;
        }

        private void QueueProfileSave()
        {
            m_ProfileStateDirty = true;
            m_ProfileNames = null;
            m_SavePending = true;
            m_SaveAt = UnityEngine.Time.unscaledTime + 0.6f;
        }

        private static string Quote(string text)
        {
            var result = new StringBuilder(text.Length + 2).Append('"');
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') result.Append('\\').Append(c);
                else if (c < 32) result.Append("\\u").Append(((int)c).ToString("x4"));
                else result.Append(c);
            }
            return result.Append('"').ToString();
        }
    }
}
