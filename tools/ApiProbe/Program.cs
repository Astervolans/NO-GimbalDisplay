using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Development helper: reads Nuclear Option's Assembly-CSharp metadata (no code execution) and
// prints the members the Gimbal Display plugin depends on, or inspects a built plugin DLL.
//
//   dotnet run -c Release -- "<game>/NuclearOption_Data/Managed" Turret WeaponStation
//   dotnet run -c Release -- "<path to GimbalDisplay.dll>" "<game folder>"
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: ApiProbe <Managed folder | plugin.dll> [type ...]");
            return 2;
        }

        string target = args[0];
        if (target.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            string game = args.Length > 1 ? args[1] : Environment.GetEnvironmentVariable("NUCLEAR_OPTION_DIR");
            if (string.IsNullOrEmpty(game))
            {
                Console.Error.WriteLine("inspecting a plugin needs the game folder: ApiProbe <plugin.dll> <game folder>");
                return 2;
            }

            Inspect(target, game);
            return 0;
        }

        string managed = target;
        var paths = new List<string>(Directory.GetFiles(managed, "*.dll"));
        var resolver = new PathAssemblyResolver(paths);
        using var context = new MetadataLoadContext(resolver, "mscorlib");
        Assembly assembly = context.LoadFromAssemblyPath(Path.Combine(managed, "Assembly-CSharp.dll"));

        Console.WriteLine("Assembly: " + assembly.FullName + "  types: " + assembly.GetTypes().Length);
        foreach (string name in args.Skip(1))
        {
            Dump(assembly, name, null);
        }

        return 0;
    }

    /// <summary>Loads a plugin DLL against the game assemblies and reports what resolves.</summary>
    private static void Inspect(string pluginPath, string game)
    {
        string managed = Path.Combine(game, "NuclearOption_Data", "Managed");
        string bepInExCore = Path.Combine(game, "BepInEx", "core");

        var paths = new List<string>(Directory.GetFiles(managed, "*.dll"));
        if (Directory.Exists(bepInExCore))
        {
            paths.AddRange(Directory.GetFiles(bepInExCore, "*.dll"));
        }

        paths.Add(Path.GetFullPath(pluginPath));

        using var context = new MetadataLoadContext(new PathAssemblyResolver(paths), "mscorlib");
        Assembly assembly = context.LoadFromAssemblyPath(Path.GetFullPath(pluginPath));

        Console.WriteLine("Assembly: " + assembly.FullName);
        foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
        {
            bool resolved;
            try
            {
                context.LoadFromAssemblyName(reference);
                resolved = true;
            }
            catch (Exception)
            {
                resolved = false;
            }

            Console.WriteLine("  ref " + reference.Name + " " + reference.Version + (resolved ? "  [ok]" : "  [MISSING]"));
        }

        Type[] types = assembly.GetTypes();
        Console.WriteLine("types: " + types.Length);
        foreach (Type type in types.Where(t => t.IsPublic).OrderBy(t => t.Name))
        {
            Console.WriteLine("  type " + type.FullName + " : " + (type.BaseType != null ? Name(type.BaseType) : "<none>"));
        }

        foreach (Type type in types)
        {
            foreach (CustomAttributeData attribute in type.GetCustomAttributesData())
            {
                if (attribute.AttributeType.Name.IndexOf("BepInPlugin", StringComparison.Ordinal) < 0) continue;
                Console.WriteLine("  BepInPlugin(" + string.Join(", ", attribute.ConstructorArguments.Select(a => a.Value)) + ")");
            }

            // Force the member signatures (which reference game types) to resolve.
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                _ = field.FieldType.Name;
            }

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                _ = method.ReturnType.Name;
                foreach (ParameterInfo parameter in method.GetParameters()) _ = parameter.ParameterType.Name;
            }
        }

        Console.WriteLine("all member signatures resolved");
    }

    private static void Dump(Assembly assembly, string name, string[] filter)
    {
        Type type = assembly.GetType(name, false);
        if (type == null)
        {
            Console.WriteLine("!! type not found: " + name);
            return;
        }

        Console.WriteLine();
        Console.WriteLine("=== " + Name(type) + " : " + (type.BaseType != null ? Name(type.BaseType) : "<none>"));
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                                   | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (FieldInfo field in type.GetFields(flags).OrderBy(f => f.Name))
        {
            Console.WriteLine("  field   " + Access(field) + (field.IsStatic ? " static" : "")
                              + " " + Name(field.FieldType) + " " + field.Name);
        }

        foreach (PropertyInfo property in type.GetProperties(flags).OrderBy(p => p.Name))
        {
            MethodInfo accessor = property.GetMethod ?? property.SetMethod;
            Console.WriteLine("  prop    " + (accessor != null ? Access(accessor) : "?") + " " + Name(property.PropertyType)
                              + " " + property.Name + " { " + (property.CanRead ? "get; " : "") + (property.CanWrite ? "set; " : "") + "}");
        }

        foreach (MethodInfo method in type.GetMethods(flags).OrderBy(m => m.Name))
        {
            if (method.IsSpecialName) continue;
            string parameters = string.Join(", ", method.GetParameters().Select(p => Name(p.ParameterType) + " " + p.Name));
            Console.WriteLine("  method  " + Access(method) + (method.IsStatic ? " static" : "")
                              + " " + Name(method.ReturnType) + " " + method.Name + "(" + parameters + ")");
        }
    }

    private static string Access(MethodBase method)
    {
        if (method.IsPublic) return "public";
        if (method.IsPrivate) return "private";
        if (method.IsFamily) return "protected";
        return "internal";
    }

    private static string Access(FieldInfo field)
    {
        if (field.IsPublic) return "public";
        if (field.IsPrivate) return "private";
        if (field.IsFamily) return "protected";
        return "internal";
    }

    private static string Name(Type type)
    {
        if (!type.IsGenericType) return type.Name;

        string baseName = type.Name.Substring(0, type.Name.IndexOf('`'));
        return baseName + "<" + string.Join(", ", type.GetGenericArguments().Select(Name)) + ">";
    }
}
