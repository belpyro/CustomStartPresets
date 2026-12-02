using System;
using System.Collections.Generic;

namespace CustomStartPresets
{
    // An ordered, lossless representation of ConfigNode, without a Unity dependency.
    public sealed class ParameterTree
    {
        public string Name { get; set; }
        public List<KeyValuePair<string, string>> Values { get; } = new List<KeyValuePair<string, string>>();
        public List<ParameterTree> Children { get; } = new List<ParameterTree>();

        public ParameterTree(string name) { Name = name ?? throw new ArgumentNullException(nameof(name)); }

        public ParameterTree Clone()
        {
            var copy = new ParameterTree(Name);
            copy.Values.AddRange(Values);
            foreach (var child in Children) copy.Children.Add(child.Clone());
            return copy;
        }

        public void SetValue(string key, string value)
        {
            Values.RemoveAll(pair => pair.Key == key);
            Values.Add(new KeyValuePair<string, string>(key, value));
        }
    }

    public sealed class PresetRecord
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Mode { get; internal set; }
        public DateTime UpdatedUtc { get; internal set; }
        public ParameterTree Parameters { get; internal set; }

        internal PresetRecord Clone() => new PresetRecord
        {
            Id = Id, Name = Name, Mode = Mode, UpdatedUtc = UpdatedUtc, Parameters = Parameters.Clone()
        };
    }
}
