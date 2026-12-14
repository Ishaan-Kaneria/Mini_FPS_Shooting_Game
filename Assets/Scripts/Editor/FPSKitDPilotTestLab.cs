#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The D pilot's Firebase Test Lab "Game Loop" start (his request 2026-12-14): adds the TEST_LOOP intent filter
    /// (mime type application/javascript) to the launcher activity of the generated Gradle project, and only while the
    /// pilot's Test Lab build sets <see cref="Active"/>. The game's own manifest is never touched: with the flag off this
    /// does nothing (checked by VerifyDPilot DP-06).
    /// </summary>
    public sealed class FPSKitDPilotTestLab : IPostGenerateGradleAndroidProject
    {
        /// <summary>Set by FPSKitDPilot.BuildAndroidTestLab around its BuildPlayer call only.</summary>
        public static bool Active;
        public const string Action = "com.google.intent.action.TEST_LOOP", Mime = "application/javascript";
        static readonly XNamespace A = "http://schemas.android.com/apk/res/android";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = false;

        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!Active) return;
            foreach (var f in new[] { Path.Combine(path, "src", "main", "AndroidManifest.xml"), Path.Combine(path, "..", "launcher", "src", "main", "AndroidManifest.xml") })
            {
                if (!File.Exists(f)) continue;
                var text = File.ReadAllText(f);
                var patched = AddTestLoop(text, true);
                if (patched != text) { File.WriteAllText(f, patched); Debug.Log($"[DPilot] Test Lab intent filter added to {f}"); }
            }
        }

        /// <summary>The manifest with the TEST_LOOP filter added to every launcher activity when <paramref name="on"/>;
        /// unchanged otherwise, or when there is no launcher activity, or when it is already there.</summary>
        public static string AddTestLoop(string manifest, bool on)
        {
            if (!on) return manifest;
            var doc = XDocument.Parse(manifest);
            bool changed = false;
            foreach (var act in doc.Descendants("activity").Concat(doc.Descendants("activity-alias")))
            {
                bool launcher = act.Elements("intent-filter").Any(f => f.Elements("category").Any(c => (string)c.Attribute(A + "name") == "android.intent.category.LAUNCHER"));
                bool has = act.Elements("intent-filter").Any(f => f.Elements("action").Any(c => (string)c.Attribute(A + "name") == Action));
                if (!launcher || has) continue;
                act.Add(new XElement("intent-filter",
                    new XElement("action", new XAttribute(A + "name", Action)),
                    new XElement("category", new XAttribute(A + "name", "android.intent.category.DEFAULT")),
                    new XElement("data", new XAttribute(A + "mimeType", Mime))));
                changed = true;
            }
            return changed ? doc.Declaration + Environment.NewLine + doc.ToString() : manifest;
        }
    }
}
#endif
