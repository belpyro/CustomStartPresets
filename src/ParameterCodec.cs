using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace CustomStartPresets
{
    public static class ParameterCodec
    {
        public static ParameterTree FromConfig(ConfigNode node)
        {
            var tree = new ParameterTree(node.name);
            foreach (ConfigNode.Value value in node.values) tree.Values.Add(new KeyValuePair<string, string>(value.name, value.value));
            foreach (ConfigNode child in node.nodes) tree.Children.Add(FromConfig(child));
            return tree;
        }

        public static ConfigNode ToConfig(ParameterTree tree)
        {
            var node = new ConfigNode(tree.Name);
            foreach (var value in tree.Values) node.AddValue(value.Key, value.Value);
            foreach (var child in tree.Children) node.AddNode(ToConfig(child));
            return node;
        }

        public static ParameterTree Capture(GameParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            using (new InvariantNumbers())
            {
                var node = new ConfigNode("PARAMETERS");
                parameters.Save(node);
                var snapshot = FromConfig(node);
                snapshot.SetValue("preset", "Custom");
                return snapshot;
            }
        }

        public static GameParameters Restore(GameParameters current, ParameterTree saved, out string[] missingSections)
        {
            if (saved == null || saved.Name != "PARAMETERS") throw new ArgumentException("Invalid parameter snapshot.");
            // Work on a separate object. A bad value or mod OnLoad must never leave
            // a half-loaded dialog, and missing/new fields keep their current values.
            var baseline = Capture(current);
            var supported = new HashSet<string>(baseline.Children.Select(node => node.Name), StringComparer.Ordinal);
            missingSections = saved.Children.Where(node => !supported.Contains(node.Name)).Select(node => node.Name).Distinct().ToArray();
            var compatible = saved.Clone();
            compatible.Children.RemoveAll(node => !supported.Contains(node.Name));
            compatible.SetValue("preset", "Custom");
            using (new InvariantNumbers())
            {
                var result = new GameParameters(ToConfig(baseline));
                result.Load(ToConfig(compatible));
                result.preset = GameParameters.Preset.Custom;
                return result;
            }
        }

        private sealed class InvariantNumbers : IDisposable
        {
            private readonly CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            public InvariantNumbers() { Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture; }
            public void Dispose() { Thread.CurrentThread.CurrentCulture = previous; }
        }
    }
}
