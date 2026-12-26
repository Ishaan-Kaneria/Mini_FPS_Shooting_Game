using System; using System.Linq; using System.Reflection;
// The game's start-up methods ([RuntimeInitializeOnLoadMethod]) in a compiled Assembly-CSharp, one per line: namespace|class|method|load type.
// A player calls only the methods in Kesar_Data/RuntimeInitializeOnLoads.json, which Unity writes at build time; local-preview rewrites the
// game's own entries from this, or a method added after the base build never runs (2026-12-27: the test stage never attached).
class P { static void Main(string[] a) {
  var asm = Assembly.LoadFrom(a[0]); Type[] ts; try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
  foreach (var t in ts.OrderBy(t => t.FullName))
    foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
      foreach (var c in m.GetCustomAttributesData().Where(c => c.AttributeType.Name == "RuntimeInitializeOnLoadMethodAttribute")) {
        int load = 0; if (c.ConstructorArguments.Count > 0) load = Convert.ToInt32(c.ConstructorArguments[0].Value);
        foreach (var n in c.NamedArguments) if (n.MemberName == "loadType") load = Convert.ToInt32(n.TypedValue.Value);
        if (t.IsNested) { Console.Error.WriteLine("nested class skipped: " + t.FullName + "." + m.Name); continue; }
        Console.WriteLine((t.Namespace ?? "") + "|" + t.Name + "|" + m.Name + "|" + load);
      } } }
