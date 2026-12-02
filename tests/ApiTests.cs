using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CustomStartPresets;

public sealed class TestModParameters : GameParameters.CustomParameterNode
{
    public enum Choice { First, Second }
    [GameParameters.CustomParameterUI("Enabled")] public bool EnabledSetting = true;
    [GameParameters.CustomFloatParameterUI("Rate")] public float Rate = 1;
    [GameParameters.CustomIntParameterUI("Count")] public int Count = 3;
    [GameParameters.CustomParameterUI("Text")] public string TextSetting = "default";
    [GameParameters.CustomParameterUI("Choice")] public Choice Selected = Choice.First;
    public override string Title => "Test mod";
    public override string DisplaySection => "Test mod";
    public override string Section => "TestMod";
    public override int SectionOrder => 0;
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override bool HasPresets => false;
}

public sealed class NewModParameters : GameParameters.CustomParameterNode
{
    [GameParameters.CustomIntParameterUI("New field")] public int Value = 8;
    public override string Title => "New mod";
    public override string DisplaySection => "New mod";
    public override string Section => "NewMod";
    public override int SectionOrder => 1;
    public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
    public override bool HasPresets => false;
}

public static class ApiTests
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++; if (!condition) throw new Exception(message);
    }
    public static void Main()
    {
        GameParameters.ParameterTypes = new List<Type> { typeof(TestModParameters) };
        var edited = new GameParameters();
        edited.Career.StartingFunds = 31415;
        edited.Career.StartingScience = 7;
        edited.Flight.CanQuickLoad = false;
        var mod = edited.CustomParams<TestModParameters>();
        mod.EnabledSetting = false; mod.Rate = 1.75f; mod.Count = 42;
        mod.TextSetting = "Мой мод & <config>\nline"; mod.Selected = TestModParameters.Choice.Second;
        var saved = ParameterCodec.Capture(edited);
        // ConfigNode normalizes string newlines during native Save. Compare to
        // its actual serialized value, not to a representation KSP cannot save.
        string serializedText = saved.Children.First(node => node.Name == "TestModParameters").Values.First(pair => pair.Key == "TextSetting").Value;
        Check(edited.preset != GameParameters.Preset.Custom, "Capture must not change live game parameters.");

        string file = Path.Combine(Path.GetTempPath(), "custom-presets-api-" + Guid.NewGuid().ToString("N"), "presets.xml");
        try
        {
            var store = new PresetStore(file); var record = store.SaveAs("CAREER", "With mods", saved);
            edited.Career.StartingFunds = 1; mod.Count = 1;
            var afterRestart = new PresetStore(file).Find("CAREER", record.Id);
            var current = new GameParameters(); current.Career.StartingFunds = 999;
            var restored = ParameterCodec.Restore(current, afterRestart.Parameters, out string[] missing);
            Check(restored.preset == GameParameters.Preset.Custom && missing.Length == 0, "Selecting a preset must restore Custom.");
            Check(restored.Career.StartingFunds == 31415 && restored.Career.StartingScience == 7 && !restored.Flight.CanQuickLoad, "Stock settings must survive restart.");
            var restoredMod = restored.CustomParams<TestModParameters>();
            Check(!restoredMod.EnabledSetting && restoredMod.Count == 42 && restoredMod.Rate == 1.75f, "Mod bool/int/float fields must survive restart.");
            Check(restoredMod.TextSetting == serializedText && restoredMod.Selected == TestModParameters.Choice.Second,
                "Mod strings and enums must survive restart. Actual text=[" + restoredMod.TextSetting + "], enum=" + restoredMod.Selected);
            Check(current.Career.StartingFunds == 999 && current.CustomParams<TestModParameters>().Count == 3, "Restoring must not mutate its source object.");

            GameParameters.ParameterTypes.Add(typeof(NewModParameters));
            var withNewMod = new GameParameters(); withNewMod.CustomParams<NewModParameters>().Value = 77;
            var partial = afterRestart.Parameters.Clone();
            partial.Children.First(node => node.Name == "TestModParameters").Values.RemoveAll(pair => pair.Key == "Count");
            withNewMod.CustomParams<TestModParameters>().Count = 66;
            var updated = ParameterCodec.Restore(withNewMod, partial, out missing);
            Check(updated.CustomParams<NewModParameters>().Value == 77, "New mods must keep current values.");
            Check(updated.CustomParams<TestModParameters>().Count == 66, "Fields added after the preset must keep current values.");

            GameParameters.ParameterTypes.Remove(typeof(TestModParameters));
            var withoutOldMod = new GameParameters();
            var compatible = ParameterCodec.Restore(withoutOldMod, afterRestart.Parameters, out missing);
            Check(missing.SequenceEqual(new[] { "TestModParameters" }) && compatible.Career.StartingFunds == 31415, "Removed mods must be reported and skipped without losing stock data.");
            Check(afterRestart.Parameters.Children.Any(node => node.Name == "TestModParameters"), "Compatibility loading must preserve the saved missing-mod data.");

            GameParameters.ParameterTypes.Add(typeof(TestModParameters));
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                var localized = new GameParameters(); localized.CustomParams<TestModParameters>().Rate = 1.75f;
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
                var localizedSnapshot = ParameterCodec.Capture(localized);
                Check(Thread.CurrentThread.CurrentCulture.Name == "ru-RU", "Saving must restore the game's numeric culture.");
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                var fromOtherLocale = ParameterCodec.Restore(new GameParameters(), localizedSnapshot, out missing);
                Check(fromOtherLocale.CustomParams<TestModParameters>().Rate == 1.75f, "Numeric settings must survive a locale change.");
                Check(Thread.CurrentThread.CurrentCulture.Name == "en-US", "Restoring must preserve the game's numeric culture.");
            }
            finally { Thread.CurrentThread.CurrentCulture = culture; }
            Console.WriteLine("Real KSP serialization tests: " + checks + " passed.");
        }
        finally { Directory.Delete(Path.GetDirectoryName(file), true); }
    }
}
