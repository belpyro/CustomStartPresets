using System;
using System.IO;
using System.Linq;
using Mono.Cecil;

public static class DependencyTests
{
    // A successful build on system Mono is insufficient: its GAC includes
    // libraries stripped from the KSP player. Check against the player itself.
    public static void Main(string[] args)
    {
        string managed = args[1];
        var resolver = new DefaultAssemblyResolver();
        foreach (string directory in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(directory);
        resolver.AddSearchDirectory(managed);
        var plugin = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = resolver });
        {
            string[] missing = MissingDependencies(plugin, managed);
            if (missing.Length > 0) throw new Exception("Plugin dependencies absent from the KSP player: " + String.Join(", ", missing));
            int members = 0;
            foreach (var member in plugin.MainModule.GetMemberReferences())
            {
                if (member is MethodReference method && method.Resolve() == null)
                    throw new Exception("Method absent from the KSP player: " + member.FullName);
                if (member is FieldReference field && field.Resolve() == null)
                    throw new Exception("Field absent from the KSP player: " + member.FullName);
                members++;
            }
            // Guard the original regression even on systems where the host GAC
            // can resolve System.Xml.Linq: it must be rejected for this player.
            plugin.MainModule.AssemblyReferences.Add(new AssemblyNameReference("System.Xml.Linq", new Version(4, 0, 0, 0)));
            if (!File.Exists(Path.Combine(managed, "System.Xml.Linq.dll")) &&
                !MissingDependencies(plugin, managed).Contains("System.Xml.Linq"))
                throw new Exception("Missing-dependency regression check failed.");
            Console.WriteLine("Player dependency checks: " + (plugin.MainModule.AssemblyReferences.Count - 1) +
                " shipped assemblies and " + members + " API references resolved; missing-library regression passed.");
        }
    }

    private static string[] MissingDependencies(AssemblyDefinition plugin, string managed) => plugin.MainModule.AssemblyReferences
        .Where(reference => !File.Exists(Path.Combine(managed, reference.Name + ".dll"))).Select(reference => reference.Name).ToArray();
}
