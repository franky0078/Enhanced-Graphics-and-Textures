using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Advanced_Graphics
{
    // Profiles live in ModsData/Enhanced_Graphics_and_Textures/Profiles/<name>/: profile.json plus the profile's own texture folder.
    internal static class TextureProfileStore
    {
        internal enum Result { Ok, Exists, InvalidName, Missing, Failed }

        private const int FormatVersion = 1;
        private const int MaxNameLength = 40;
        private const string ProfileFile = "profile.json";

        internal static string ProfilesRoot => Path.Combine(TextureStorage.DataRoot, "Profiles");
        private static string DeletedRoot => Path.Combine(ProfilesRoot, "_Deleted");
        private static string ProfileFolder(string name) => Path.Combine(ProfilesRoot, name);
        private static string TextureFolder(string name) => Path.Combine(ProfileFolder(name), "Textures");

        // Folder names double as display names; characters Windows does not allow in file names are rejected.
        internal static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            if (name.Length > MaxNameLength || name.StartsWith("_", StringComparison.Ordinal) ||
                name.EndsWith(".", StringComparison.Ordinal) || name == "." || name == "..") return null;
            foreach (char c in name)
                if (c < 32 || Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 || "<>:\"/\\|?*".IndexOf(c) >= 0) return null;
            return name;
        }

        internal static List<string> List()
        {
            var names = new List<string>();
            try
            {
                if (!Directory.Exists(ProfilesRoot)) return names;
                foreach (string folder in Directory.GetDirectories(ProfilesRoot))
                {
                    string name = Path.GetFileName(folder);
                    if (CleanName(name) == name && File.Exists(Path.Combine(folder, ProfileFile))) names.Add(name);
                }
            }
            catch (Exception ex) { Mod.log.Error(ex, "Texture profiles could not be listed."); }
            names.Sort(StringComparer.CurrentCultureIgnoreCase);
            return names;
        }

        internal static bool Exists(string name) =>
            CleanName(name) == name && File.Exists(Path.Combine(ProfileFolder(name), ProfileFile));

        // Switches the texture folders to the profile; null or empty = shared folder.
        internal static void UseTextures(string name)
        {
            TextureStorage.ProfileRoot = !string.IsNullOrEmpty(name) && Exists(name) ? TextureFolder(name) : null;
            TextureStorage.EnsureDirectories();
        }

        // A new profile starts with a copy of the textures in use.
        internal static Result Create(string name, Dictionary<string, string> values)
        {
            name = CleanName(name);
            if (name == null) return Result.InvalidName;
            if (Directory.Exists(ProfileFolder(name))) return Result.Exists;
            try
            {
                Directory.CreateDirectory(ProfileFolder(name));
                CopyTextures(TextureStorage.Root, TextureFolder(name));
                Write(name, values);
                return Result.Ok;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Texture profile " + name + " could not be created.");
                return Result.Failed;
            }
        }

        internal static Result Save(string name, Dictionary<string, string> values)
        {
            if (!Exists(name)) return Result.Missing;
            try
            {
                Write(name, values);
                return Result.Ok;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Texture profile " + name + " could not be saved.");
                return Result.Failed;
            }
        }

        internal static Result Load(string name, out Dictionary<string, string> values)
        {
            values = null;
            if (!Exists(name)) return Result.Missing;
            try
            {
                values = Read(File.ReadAllText(Path.Combine(ProfileFolder(name), ProfileFile), Encoding.UTF8));
                return values != null ? Result.Ok : Result.Failed;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Texture profile " + name + " could not be read.");
                return Result.Failed;
            }
        }

        // Deleted profiles are moved to Profiles/_Deleted, so their textures can still be recovered.
        internal static Result Delete(string name, out string movedTextures)
        {
            movedTextures = null;
            if (!Exists(name)) return Result.Missing;
            try
            {
                Directory.CreateDirectory(DeletedRoot);
                string target = Path.Combine(DeletedRoot, name + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture));
                Directory.Move(ProfileFolder(name), target);
                movedTextures = Path.Combine(target, "Textures");
                return Result.Ok;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Texture profile " + name + " could not be deleted.");
                return Result.Failed;
            }
        }

        // Texture folders, relative to a texture root; each one belongs to one surface.
        internal static readonly string[] SurfaceFolders = {
            "Road", Path.Combine("Road", "Cracks"), Path.Combine("Road", "TireTracks"), "Sidewalk", Path.Combine("Sidewalk", "Curb"),
            "AlleySidewalk", "Footpath", "Harbor", "HarborSidewalk", Path.Combine("HarborSidewalk", "Curb"), "Grass", "Rail", Path.Combine("Rail", "Crossing"), "Gravel", "GravelSidewalk" };

        internal static HashSet<string> ChangedFolders(string oldRoot, string newRoot)
        {
            var changed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string folder in SurfaceFolders)
            {
                try
                {
                    if (!SameFiles(Path.Combine(oldRoot, folder), Path.Combine(newRoot, folder))) changed.Add(folder);
                }
                catch (Exception) { changed.Add(folder); }
            }
            return changed;
        }

        private static bool SameFiles(string a, string b)
        {
            var left = Directory.Exists(a) ? Directory.GetFiles(a) : new string[0];
            var right = Directory.Exists(b) ? Directory.GetFiles(b) : new string[0];
            if (left.Length != right.Length) return false;
            foreach (string file in left)
            {
                string other = Path.Combine(b, Path.GetFileName(file));
                if (!File.Exists(other)) return false;
                var x = new FileInfo(file);
                var y = new FileInfo(other);
                if (x.Length != y.Length || x.LastWriteTimeUtc != y.LastWriteTimeUtc) return false;
            }
            return true;
        }

        private static void CopyTextures(string source, string target)
        {
            Directory.CreateDirectory(target);
            if (!Directory.Exists(source)) return;
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            foreach (string folder in Directory.GetDirectories(source))
            {
                string name = Path.GetFileName(folder);
                if (string.Equals(name, "Diagnostics", StringComparison.OrdinalIgnoreCase)) continue;
                CopyTextures(folder, Path.Combine(target, name));
            }
        }

        private static void Write(string name, Dictionary<string, string> values)
        {
            var keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.Ordinal);
            var json = new StringBuilder();
            json.Append("{\n  \"format\": ").Append(FormatVersion.ToString(CultureInfo.InvariantCulture))
                .Append(",\n  \"mod\": ").Append(Quote(typeof(Mod).Assembly.GetName().Version?.ToString(3) ?? ""))
                .Append(",\n  \"name\": ").Append(Quote(name))
                .Append(",\n  \"settings\": {");
            for (int i = 0; i < keys.Count; i++)
                json.Append(i == 0 ? "\n    " : ",\n    ").Append(Quote(keys[i])).Append(": ").Append(Quote(values[keys[i]]));
            json.Append("\n  }\n}\n");
            string path = Path.Combine(ProfileFolder(name), ProfileFile);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, json.ToString(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }

        private static string Quote(string text)
        {
            var result = new StringBuilder(text.Length + 2).Append('"');
            foreach (char c in text)
            {
                switch (c)
                {
                    case '"': result.Append("\\\""); break;
                    case '\\': result.Append("\\\\"); break;
                    case '\n': result.Append("\\n"); break;
                    case '\r': result.Append("\\r"); break;
                    case '\t': result.Append("\\t"); break;
                    default:
                        if (c < 32) result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else result.Append(c);
                        break;
                }
            }
            return result.Append('"').ToString();
        }

        // Reads the "settings" object; values may be strings, numbers or true/false.
        private static Dictionary<string, string> Read(string json)
        {
            var reader = new JsonReader(json);
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            reader.Expect('{');
            if (reader.TryConsume('}')) return null;
            do
            {
                string key = reader.ReadString();
                reader.Expect(':');
                if (key == "settings" && reader.Peek() == '{')
                {
                    reader.Expect('{');
                    if (reader.TryConsume('}')) continue;
                    do
                    {
                        string name = reader.ReadString();
                        reader.Expect(':');
                        values[name] = reader.ReadScalar();
                    } while (reader.TryConsume(','));
                    reader.Expect('}');
                }
                else reader.Skip();
            } while (reader.TryConsume(','));
            reader.Expect('}');
            return values.Count > 0 ? values : null;
        }

        private sealed class JsonReader
        {
            private readonly string m_Text;
            private int m_Index;

            internal JsonReader(string text) { m_Text = text ?? ""; }

            internal char Peek()
            {
                SkipWhitespace();
                return m_Index < m_Text.Length ? m_Text[m_Index] : '\0';
            }

            internal bool TryConsume(char c)
            {
                if (Peek() != c) return false;
                m_Index++;
                return true;
            }

            internal void Expect(char c)
            {
                if (!TryConsume(c)) throw new FormatException("Expected '" + c + "' at " + m_Index + ".");
            }

            internal string ReadString()
            {
                Expect('"');
                var result = new StringBuilder();
                while (m_Index < m_Text.Length)
                {
                    char c = m_Text[m_Index++];
                    if (c == '"') return result.ToString();
                    if (c != '\\') { result.Append(c); continue; }
                    if (m_Index >= m_Text.Length) break;
                    char escape = m_Text[m_Index++];
                    switch (escape)
                    {
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'u':
                            if (m_Index + 4 > m_Text.Length) throw new FormatException("Invalid escape.");
                            result.Append((char)int.Parse(m_Text.Substring(m_Index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            m_Index += 4;
                            break;
                        default: result.Append(escape); break;
                    }
                }
                throw new FormatException("Unterminated string.");
            }

            internal string ReadScalar()
            {
                char c = Peek();
                if (c == '"') return ReadString();
                int start = m_Index;
                while (m_Index < m_Text.Length && ",}] \t\r\n".IndexOf(m_Text[m_Index]) < 0) m_Index++;
                if (m_Index == start) throw new FormatException("Expected a value at " + start + ".");
                return m_Text.Substring(start, m_Index - start);
            }

            internal void Skip()
            {
                char c = Peek();
                if (c == '{' || c == '[')
                {
                    char close = c == '{' ? '}' : ']';
                    m_Index++;
                    if (TryConsume(close)) return;
                    do
                    {
                        if (c == '{')
                        {
                            ReadString();
                            Expect(':');
                        }
                        Skip();
                    } while (TryConsume(','));
                    Expect(close);
                }
                else ReadScalar();
            }

            private void SkipWhitespace()
            {
                while (m_Index < m_Text.Length && char.IsWhiteSpace(m_Text[m_Index])) m_Index++;
            }
        }
    }
}
