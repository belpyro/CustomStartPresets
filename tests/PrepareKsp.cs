using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

public static class PrepareKsp
{
    public static void Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(args[0]));
        var assembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = resolver });
        var menu = assembly.MainModule.GetType("DifficultyOptionsMenu");
        Require(menu.Fields.Any(field => field.Name == "gPars" && field.FieldType.FullName == "GameParameters"), "gPars API");
        Require(menu.Fields.Any(field => field.Name == "gameMode" && field.FieldType.FullName == "Game/Modes"), "gameMode API");
        Require(menu.Fields.Any(field => field.Name == "isNewGame" && field.FieldType.FullName == "System.Boolean"), "new-game API");
        var dropdown = assembly.MainModule.GetType("TMPro.TMP_Dropdown");
        Require(dropdown.Methods.Any(method => method.Name == "get_onItemSelected"), "explicit dropdown selection event");
        var gp = assembly.MainModule.GetType("GameParameters");
        Require(gp.Methods.Single(method => method.Name == "Save").Body.Instructions.Any(instruction =>
            instruction.Operand is FieldReference field && field.Name == "customParams"), "stock save includes mod parameter nodes");

        // Headless tests cannot run Unity's assembly discovery. Remove ONLY its
        // invocation from the test copy, then register representative nodes in the
        // harness. ConfigNode and all production Save/Load bodies stay unchanged.
        var initializer = gp.Methods.Single(method => method.Name == ".cctor");
        var discovery = initializer.Body.Instructions.Single(instruction => instruction.Operand is MethodReference method && method.Name == "GenerateParameterTypes");
        discovery.OpCode = OpCodes.Nop; discovery.Operand = null;
        assembly.Write(args[1]);
        Console.WriteLine("KSP 1.12 API contract: passed; headless test copy prepared.");
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Unsupported KSP API: " + message);
    }
}
