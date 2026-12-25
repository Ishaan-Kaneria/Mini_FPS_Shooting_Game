using System; using System.Linq; using System.Reflection;
class P { static void Main(string[] a) {
  var asm = Assembly.LoadFrom(a[0]); Type[] ts; try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types.Where(t => t != null).ToArray(); }
  foreach (var t in ts.OrderBy(t => t.FullName)) {
    bool ser = t.IsSerializable || IsUnity(t); if (!ser) continue;
    var fs = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
      .Where(f => !f.IsNotSerialized && (f.IsPublic || f.GetCustomAttributesData().Any(c => c.AttributeType.Name == "SerializeField" || c.AttributeType.Name == "SerializeReference")));
    foreach (var f in fs) Console.WriteLine(t.FullName + "." + f.Name + " : " + f.FieldType.FullName);
  } }
  static bool IsUnity(Type t) { for (var b = t.BaseType; b != null; b = b.BaseType) if (b.FullName == "UnityEngine.Object") return true; return false; }
}
