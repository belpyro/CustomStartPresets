using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomStartPresets;

public static class StoreTests
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); } catch (T) { checks++; return; }
        throw new Exception(message);
    }
    private static ParameterTree Tree(string setting)
    {
        var root = new ParameterTree("PARAMETERS"); root.SetValue("preset", "Custom");
        var mod = new ParameterTree("SomeModSettings");
        mod.Values.Add(new KeyValuePair<string, string>("text", setting));
        mod.Values.Add(new KeyValuePair<string, string>("repeated", "1"));
        mod.Values.Add(new KeyValuePair<string, string>("repeated", "2"));
        mod.Children.Add(new ParameterTree("nested")); root.Children.Add(mod); return root;
    }
    private static string Value(PresetRecord preset) => preset.Parameters.Children[0].Values[0].Value;
    public static void Main()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "custom-presets-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            string file = Path.Combine(scratch, "main/presets.xml");
            var store = new PresetStore(file);
            Check(store.List("CAREER").Length == 0 && !File.Exists(file), "Opening a dialog must not write files.");
            var original = Tree("Кириллица & <xml> {config} \"quoted\"\nline\r\nnext");
            var first = store.SaveAs("CAREER", "Учебный <RP-1> & mods", original);
            original.Children[0].Values.Clear();
            Check(Value(store.Find("CAREER", first.Id)).Contains("Кириллица"), "Save must detach mutable input.");
            var reopened = new PresetStore(file);
            Check(Value(reopened.Find("CAREER", first.Id)) == Value(first), "Restart must preserve exact Unicode and multiline text.");
            Check(reopened.Find("CAREER", first.Id).Parameters.Children[0].Values.Count == 3, "Duplicate ConfigNode keys must survive.");
            Check(reopened.Find("CAREER", first.Id).Parameters.Children[0].Children.Count == 1, "Nested mod data must survive.");
            Check(reopened.LastSelected("CAREER") == first.Id, "Save must remember Custom selection.");
            var second = reopened.SaveAs("CAREER", "Строгий", Tree("strict"));
            reopened.Select("CAREER", first.Id);
            var afterSelection = new PresetStore(file);
            Check(afterSelection.LastSelected("CAREER") == first.Id, "Dropdown selection must persist across restart.");
            Check(Value(afterSelection.Find("CAREER", second.Id)) == "strict", "Selection must not overwrite presets.");
            var copy = afterSelection.Find("CAREER", first.Id); copy.Parameters.Children.Clear();
            Check(afterSelection.Find("CAREER", first.Id).Parameters.Children.Count == 1, "Returned snapshots must be detached.");
            Throws<ArgumentException>(() => afterSelection.SaveAs("CAREER", "строгий", Tree("x")), "Duplicate names must require explicit overwrite.");
            var science = afterSelection.SaveAs("SCIENCE_SANDBOX", "Строгий", Tree("science"));
            Check(afterSelection.List("CAREER").Length == 2 && afterSelection.List("SCIENCE_SANDBOX").Length == 1, "Game modes must be isolated.");
            Throws<ArgumentException>(() => afterSelection.Select("SANDBOX", science.Id), "Cross-mode restoration must be rejected.");
            afterSelection.Overwrite("CAREER", first.Id, Tree("updated"));
            Check(Value(new PresetStore(file).Find("CAREER", first.Id)) == "updated", "Explicit overwrite must survive restart.");
            afterSelection.Delete("CAREER", first.Id);
            var afterDelete = new PresetStore(file);
            Check(afterDelete.Find("CAREER", first.Id) == null && afterDelete.LastSelected("CAREER") == "", "Deleting last Custom must clear its selection.");
            Check(afterDelete.LastSelected("SCIENCE_SANDBOX") == science.Id, "Deleting a career preset must not change another mode.");
            Throws<ArgumentException>(() => afterDelete.SaveAs("CAREER", "\n", Tree("x")), "Invalid names must not corrupt the library.");

            // Existing schema-1 files must survive the XML implementation change.
            string legacyFile = Path.Combine(scratch, "legacy.xml");
            const string legacyId = "0123456789abcdef0123456789abcdef";
            File.WriteAllText(legacyFile, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<CustomStartPresets version=\"1\"><Preset id=\"" + legacyId + "\" name=\"Мой &amp; RP-1\" mode=\"CAREER\" updatedUtc=\"2026-11-26T10:00:00.0000000Z\">" +
                "<Node name=\"PARAMETERS\"><Value name=\"preset\">Custom</Value><Node name=\"SomeModSettings\">" +
                "<Value name=\"text\">legacy &amp; &lt;xml&gt;&#xD;&#xA;line</Value></Node></Node></Preset>" +
                "<LastSelected mode=\"CAREER\" id=\"" + legacyId + "\"/></CustomStartPresets>");
            var legacy = new PresetStore(legacyFile);
            Check(legacy.Find("CAREER", legacyId)?.Name == "Мой & RP-1" && legacy.LastSelected("CAREER") == legacyId,
                "Existing preset names and remembered selections must survive the update.");
            Check(Value(legacy.Find("CAREER", legacyId)) == "legacy & <xml>\r\nline", "Legacy entities and line breaks must be decoded without data loss.");
            legacy.SaveAs("CAREER", "new", Tree("new"));
            Check(Value(new PresetStore(legacyFile).Find("CAREER", legacyId)) == "legacy & <xml>\r\nline", "Updating a legacy library must preserve its existing data.");

            string recoveryFile = Path.Combine(scratch, "recovery.xml");
            var recovery = new PresetStore(recoveryFile);
            var backedUp = recovery.SaveAs("CAREER", "backup", Tree("backup"));
            recovery.SaveAs("CAREER", "newer", Tree("newer"));
            string backup = File.ReadAllText(recoveryFile + ".bak");
            File.WriteAllText(recoveryFile, "<broken>");
            var recovered = new PresetStore(recoveryFile);
            Check(!recovered.ReadOnly && recovered.Warning.Length > 0 && recovered.Find("CAREER", backedUp.Id) != null, "Corrupt primary must recover from backup.");
            recovered.SaveAs("CAREER", "after recovery", Tree("ok"));
            Check(File.ReadAllText(recoveryFile + ".bak") == backup, "Recovery must not replace a valid backup with corrupt bytes.");
            Check(new PresetStore(recoveryFile).List("CAREER").Length == 2, "Recovered library must be writable and readable.");

            string brokenFile = Path.Combine(scratch, "broken.xml"); File.WriteAllText(brokenFile, "<broken>");
            var broken = new PresetStore(brokenFile);
            Check(broken.ReadOnly, "Unrecoverable data must be protected from overwrite.");
            Throws<InvalidOperationException>(() => broken.SaveAs("CAREER", "no", Tree("x")), "Writing an unreadable library must fail.");
            Check(File.ReadAllText(brokenFile) == "<broken>", "Corrupt library must stay available for recovery.");

            string futureFile = Path.Combine(scratch, "future.xml");
            File.WriteAllText(futureFile, "<CustomStartPresets version=\"99\"/>");
            File.Copy(file, futureFile + ".bak");
            var future = new PresetStore(futureFile);
            Check(future.ReadOnly && future.List("CAREER").Length == 0, "A future schema must not silently fall back to stale data.");
            Throws<InvalidOperationException>(() => future.SaveAs("CAREER", "no", Tree("x")), "Future files must not be downgraded.");

            string blocked = Path.Combine(scratch, "blocked"); Directory.CreateDirectory(blocked);
            var blockedStore = new PresetStore(blocked);
            Throws<IOException>(() => blockedStore.SaveAs("CAREER", "fail", Tree("x")), "Failed disk replacement must be reported.");
            Check(blockedStore.List("CAREER").Length == 0 && blockedStore.LastSelected("CAREER") == "", "Failed writes must not modify in-memory data.");
            Check(!Directory.GetFiles(scratch, "*.tmp", SearchOption.AllDirectories).Any(), "Failed writes must clean temporary files.");
            Console.WriteLine("Store tests: " + checks + " passed.");
        }
        finally { Directory.Delete(scratch, true); }
    }
}
