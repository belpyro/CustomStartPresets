using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace CustomStartPresets
{
    public sealed class PresetStore
    {
        private const int SchemaVersion = 1;
        private const int MaxPresets = 256;
        private const long MaxFileSize = 4 * 1024 * 1024;
        private readonly string file;
        private List<PresetRecord> records = new List<PresetRecord>();
        private Dictionary<string, string> last = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool recovered;
        public string Warning { get; private set; } = "";
        public bool ReadOnly { get; private set; }

        public PresetStore(string file)
        {
            this.file = Path.GetFullPath(file);
            Load();
        }

        public PresetRecord[] List(string mode) => records.Where(record => record.Mode == mode)
            .OrderBy(record => record.Name, StringComparer.CurrentCultureIgnoreCase).Select(record => record.Clone()).ToArray();

        public PresetRecord Find(string mode, string id) => records.FirstOrDefault(record => record.Mode == mode && record.Id == id)?.Clone();

        public PresetRecord FindByName(string mode, string name) => records.FirstOrDefault(record => record.Mode == mode &&
            String.Equals(record.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.Clone();

        public string LastSelected(string mode) => last.TryGetValue(mode, out string id) ? id : "";

        public PresetRecord SaveAs(string mode, string name, ParameterTree parameters)
        {
            ValidateName(name);
            if (FindByName(mode, name) != null) throw new ArgumentException("A preset with this name already exists.");
            if (records.Count >= MaxPresets) throw new InvalidOperationException("The preset library is full (256 presets).");
            var record = new PresetRecord
            {
                Id = Guid.NewGuid().ToString("N"), Name = name.Trim(), Mode = mode,
                UpdatedUtc = DateTime.UtcNow, Parameters = parameters.Clone()
            };
            var next = records.Select(item => item.Clone()).ToList();
            next.Add(record);
            var selection = new Dictionary<string, string>(last, StringComparer.Ordinal) { [mode] = record.Id };
            Commit(next, selection);
            return record.Clone();
        }

        public void Overwrite(string mode, string id, ParameterTree parameters)
        {
            var next = records.Select(record => record.Clone()).ToList();
            var recordToUpdate = next.FirstOrDefault(record => record.Mode == mode && record.Id == id);
            if (recordToUpdate == null) throw new ArgumentException("Preset not found.");
            recordToUpdate.Parameters = parameters.Clone();
            recordToUpdate.UpdatedUtc = DateTime.UtcNow;
            var selection = new Dictionary<string, string>(last, StringComparer.Ordinal) { [mode] = id };
            Commit(next, selection);
        }

        public void Select(string mode, string id)
        {
            if (Find(mode, id) == null) throw new ArgumentException("Preset not found for this game mode.");
            if (LastSelected(mode) == id) return;
            var selection = new Dictionary<string, string>(last, StringComparer.Ordinal) { [mode] = id };
            Commit(records, selection);
        }

        public void Delete(string mode, string id)
        {
            if (Find(mode, id) == null) throw new ArgumentException("Preset not found for this game mode.");
            var next = records.Where(record => record.Id != id).Select(record => record.Clone()).ToList();
            var selection = new Dictionary<string, string>(last, StringComparer.Ordinal);
            if (LastSelected(mode) == id) selection.Remove(mode);
            Commit(next, selection);
        }

        public static void ValidateName(string name)
        {
            if (String.IsNullOrWhiteSpace(name) || name.Trim().Length > 64 || name.Any(Char.IsControl))
                throw new ArgumentException("Use a name of 1–64 characters without line breaks.");
        }

        private void Load()
        {
            if (!File.Exists(file) && !File.Exists(file + ".bak")) return;
            try { Read(file); }
            catch (FutureSchemaException ex) { ReadOnly = true; Warning = ex.Message; }
            catch (Exception ex) when (IsReadError(ex))
            {
                try
                {
                    Read(file + ".bak");
                    recovered = true;
                    Warning = "Preset library recovered from its backup.";
                }
                catch (Exception backupError) when (IsReadError(backupError) || backupError is FutureSchemaException)
                {
                    ReadOnly = true;
                    Warning = "Cannot read the preset library. Files were left untouched. " + ex.Message;
                }
            }
        }

        private static bool IsReadError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is XmlException || ex is FormatException || ex is ArgumentException || ex is InvalidDataException;

        private void Read(string path)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxFileSize
            };
            var document = new XmlDocument { XmlResolver = null };
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > MaxFileSize) throw new InvalidDataException("Preset library is too large.");
                using (var reader = XmlReader.Create(stream, settings)) document.Load(reader);
            }
            var root = document.DocumentElement;
            if (root == null || root.Name != "CustomStartPresets" || root.NamespaceURI.Length != 0)
                throw new InvalidDataException("Invalid preset library.");
            if (Required(root, "version") != SchemaVersion.ToString(CultureInfo.InvariantCulture))
                throw new FutureSchemaException("Unsupported preset library version. Update Custom Start Presets; the file was left untouched.");
            var loaded = new List<PresetRecord>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in Elements(root, "Preset"))
            {
                if (loaded.Count >= MaxPresets) throw new InvalidDataException("Too many presets.");
                var id = Required(element, "id");
                if (!Guid.TryParseExact(id, "N", out _) || !ids.Add(id)) throw new InvalidDataException("Invalid or duplicate preset ID.");
                var name = Required(element, "name"); ValidateName(name);
                string mode = Required(element, "mode");
                if (loaded.Any(item => item.Mode == mode && String.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Duplicate preset name.");
                var nodes = Elements(element, "Node").ToArray();
                if (nodes.Length != 1) throw new InvalidDataException("A preset must contain one parameter tree.");
                var tree = ReadTree(nodes[0], 0);
                if (tree.Name != "PARAMETERS") throw new InvalidDataException("Missing PARAMETERS tree.");
                loaded.Add(new PresetRecord
                {
                    Id = id, Name = name, Mode = mode,
                    UpdatedUtc = DateTime.Parse(Required(element, "updatedUtc"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    Parameters = tree
                });
            }
            var selection = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in Elements(root, "LastSelected"))
            {
                string mode = Required(entry, "mode"), id = Required(entry, "id");
                if (loaded.Any(record => record.Mode == mode && record.Id == id)) selection[mode] = id;
            }
            records = loaded;
            last = selection;
        }

        private static IEnumerable<XmlElement> Elements(XmlElement parent, string name = null)
        {
            foreach (XmlNode child in parent.ChildNodes)
                if (child is XmlElement element && (name == null || (element.Name == name && element.NamespaceURI.Length == 0)))
                    yield return element;
        }

        private static string Required(XmlElement element, string name)
        {
            string value = element.GetAttribute(name);
            if (String.IsNullOrEmpty(value)) throw new InvalidDataException("Missing attribute: " + name);
            return value;
        }

        private static ParameterTree ReadTree(XmlElement element, int depth)
        {
            if (depth > 48) throw new InvalidDataException("Parameter tree is too deep.");
            var tree = new ParameterTree(Required(element, "name"));
            foreach (var child in Elements(element))
            {
                if (child.Name == "Value" && child.NamespaceURI.Length == 0)
                    tree.Values.Add(new KeyValuePair<string, string>(Required(child, "name"), child.InnerText));
                else if (child.Name == "Node" && child.NamespaceURI.Length == 0) tree.Children.Add(ReadTree(child, depth + 1));
                else throw new InvalidDataException("Unknown parameter tree element.");
            }
            return tree;
        }

        private static void WriteTree(XmlWriter writer, ParameterTree tree)
        {
            writer.WriteStartElement("Node"); writer.WriteAttributeString("name", tree.Name);
            foreach (var pair in tree.Values)
            {
                writer.WriteStartElement("Value"); writer.WriteAttributeString("name", pair.Key);
                writer.WriteString(pair.Value); writer.WriteEndElement();
            }
            foreach (var child in tree.Children) WriteTree(writer, child);
            writer.WriteEndElement();
        }

        private static void WriteLibrary(XmlWriter writer, List<PresetRecord> next, Dictionary<string, string> selection)
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("CustomStartPresets");
            writer.WriteAttributeString("version", SchemaVersion.ToString(CultureInfo.InvariantCulture));
            foreach (var record in next)
            {
                writer.WriteStartElement("Preset");
                writer.WriteAttributeString("id", record.Id);
                writer.WriteAttributeString("name", record.Name);
                writer.WriteAttributeString("mode", record.Mode);
                writer.WriteAttributeString("updatedUtc", record.UpdatedUtc.ToString("o", CultureInfo.InvariantCulture));
                WriteTree(writer, record.Parameters);
                writer.WriteEndElement();
            }
            foreach (var pair in selection.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.WriteStartElement("LastSelected");
                writer.WriteAttributeString("mode", pair.Key); writer.WriteAttributeString("id", pair.Value);
                writer.WriteEndElement();
            }
            writer.WriteEndElement(); writer.WriteEndDocument();
        }

        private void Commit(List<PresetRecord> next, Dictionary<string, string> selection)
        {
            if (ReadOnly) throw new InvalidOperationException(Warning);
            string directory = Path.GetDirectoryName(file);
            Directory.CreateDirectory(directory);
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineHandling = NewLineHandling.Entitize };
                    using (var writer = XmlWriter.Create(stream, settings)) WriteLibrary(writer, next, selection);
                    if (stream.Length > MaxFileSize) throw new InvalidOperationException("Preset library would exceed 4 MiB.");
                    stream.Flush(true);
                }
                if (File.Exists(file)) File.Replace(temporary, file, recovered ? null : file + ".bak");
                else File.Move(temporary, file);
                records = next;
                last = selection;
                recovered = false;
                Warning = "";
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private sealed class FutureSchemaException : Exception
        {
            public FutureSchemaException(string message) : base(message) { }
        }
    }
}
