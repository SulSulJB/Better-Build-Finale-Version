// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Placement module written by Sinay for Better Build.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

// Build helper of Better Build's placement module (src/Placement, the assembly
// BetterBuild.PlacementFix). Two steps the C# compiler cannot do:
//
//   publicize IN_DIR OUT_DIR
//       copies the game's DLLs with every type, method and field made public, so that the
//       module's sources compile against them (the game does not check access at run time);
//
//   clone HELPER.dll REFERENCES_DIR OUT.dll
//       adds the game's interface IOverrideHandToolCloneObject to the module's carrier and
//       marks its two clone methods virtual, final, new slot (the interface cannot be
//       implemented in C# against the references). From the module author's patch tool.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;

static class Program
{
    static readonly string[] Framework = { "mscorlib", "System", "System.Xml" };

    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "publicize")
        {
            Directory.CreateDirectory(args[2]);

            foreach (string path in Directory.GetFiles(args[1], "*.dll"))
            {
                string target = Path.Combine(args[2], Path.GetFileName(path));

                // The .NET libraries are compiled against as they are: the module reads no
                // member of them that is not public, and their reference copies (Mono's
                // 2.0 profile, Visual Studio's .NET 2.0) cannot always be rewritten.
                if (Framework.Contains(Path.GetFileNameWithoutExtension(path)))
                {
                    File.Copy(path, target, true);
                    Console.WriteLine("as is     " + Path.GetFileName(target));
                    continue;
                }

                Publicize(path, target, args[1]);
            }

            return 0;
        }

        if (args.Length == 4 && args[0] == "clone")
        {
            Clone(args[1], args[2], args[3]);
            return 0;
        }

        Console.Error.WriteLine("usage: publicize IN_DIR OUT_DIR | clone HELPER.dll REFERENCES_DIR OUT.dll");
        return 2;
    }

    static void Publicize(string source, string target, string directory)
    {
        DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(directory);

        using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(source,
            new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate }))
        {
            foreach (TypeDefinition type in assembly.MainModule.Types)
            {
                Open(type);
            }

            assembly.Write(target);
        }

        Console.WriteLine("public    " + Path.GetFileName(target));
    }

    static void Open(TypeDefinition type)
    {
        if (type.IsNested)
        {
            type.IsNestedPublic = true;
        }
        else
        {
            type.IsPublic = true;
        }

        foreach (MethodDefinition method in type.Methods)
        {
            method.IsPublic = true;
        }

        // An event whose delegate field has its name gives way to the field (both would
        // answer to the same name): the module reads and replaces such delegates, as the
        // game's own classes do; += and -= on the field still compile.
        foreach (FieldDefinition field in type.Fields)
        {
            EventDefinition same = type.Events.FirstOrDefault(e => e.Name == field.Name);

            if (same != null)
            {
                type.Events.Remove(same);
            }

            field.IsPublic = true;
        }

        foreach (TypeDefinition nested in type.NestedTypes)
        {
            Open(nested);
        }
    }

    static void Clone(string helperPath, string references, string target)
    {
        DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(references);

        using (AssemblyDefinition helper = AssemblyDefinition.ReadAssembly(helperPath, new ReaderParameters { AssemblyResolver = resolver }))
        {
            TypeDefinition carrier = helper.MainModule.Types.Single(t => t.Name == "ContinuousScaleCarrier");
            AssemblyDefinition game = resolver.Resolve(helper.MainModule.AssemblyReferences.Single(r => r.Name == "Sims3GameplaySystems"));
            TypeDefinition clone = game.MainModule.GetType("Sims3.Gameplay.Interfaces.IOverrideHandToolCloneObject");

            if (clone == null)
            {
                throw new Exception("The game's clone interface was not found.");
            }

            if (!carrier.Interfaces.Any(i => i.InterfaceType.Name == clone.Name))
            {
                carrier.Interfaces.Add(new InterfaceImplementation(helper.MainModule.ImportReference(clone)));
            }

            foreach (string name in new[] { "HandToolGetObjectForClone", "HandToolCloneObject" })
            {
                carrier.Methods.Single(m => m.Name == name).Attributes |=
                    MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.NewSlot | MethodAttributes.HideBySig;
            }

            helper.Write(target);
        }

        using (AssemblyDefinition written = AssemblyDefinition.ReadAssembly(target))
        {
            TypeDefinition carrier = written.MainModule.Types.Single(t => t.Name == "ContinuousScaleCarrier");

            if (!carrier.Interfaces.Any(i => i.InterfaceType.Name == "IOverrideHandToolCloneObject"))
            {
                throw new Exception("The clone interface is missing from the carrier.");
            }

            foreach (string name in new[] { "HandToolGetObjectForClone", "HandToolCloneObject" })
            {
                MethodDefinition method = carrier.Methods.Single(m => m.Name == name);

                if (!method.IsVirtual || !method.IsFinal || !method.IsNewSlot)
                {
                    throw new Exception("The clone method " + name + " has the wrong flags.");
                }
            }
        }

        Console.WriteLine("clone     " + Path.GetFileName(target));
    }
}
