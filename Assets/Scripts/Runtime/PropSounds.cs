using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Material-specific impact sounds for physical props, synthesised once at run time (no audio assets): a woody knock,
/// a ceramic clink, a ringing steel or electronics hit, a soft paper or cloth thud, and a shatter. The physics prototype's
/// stand-ins until recorded clips exist; the same lookup (material, heavy) will return authored clips later.
/// The cache is cleared on subsystem registration (domain reload is off).
/// </summary>
public static class PropSounds
{
    static readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _cache.Clear();

    const int Rate = 22050;

    /// <summary>The library's construction-material names, folded onto the five sound families.</summary>
    public static string Family(string material) => material switch
    {
        "sheesham" or "painted_wood" or "painted wood" or "wood" or "masonry" => "wood",
        "steel" or "aluminium" or "brass" => "steel",
        "glass" or "ceramic" or "terracotta" => "ceramic",
        "paper" => "paper",
        "fabric" or "plastic" => "fabric",
        "electronics" => "electronics",
        "shatter" => "shatter",
        _ => "wood",
    };

    public static AudioClip Get(string material, bool heavy)
    {
        material = Family(material);
        string key = material + (heavy ? "_h" : "_l");
        if (_cache.TryGetValue(key, out var clip) && clip != null) return clip;
        clip = Make(material, heavy);
        _cache[key] = clip;
        return clip;
    }

    static AudioClip Make(string material, bool heavy)
    {
        float len = material switch { "steel" => 0.7f, "electronics" => 0.45f, "ceramic" => 0.3f, "shatter" => 0.6f, _ => 0.22f };
        int n = Mathf.CeilToInt(len * Rate);
        var data = new float[n];
        var rng = new System.Random(material.GetHashCode() ^ (heavy ? 7 : 3));
        float low = 0f;
        float pitch = heavy ? 0.7f : 1f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = (float)(rng.NextDouble() * 2 - 1);
            float s;
            switch (material)
            {
                case "ceramic":
                    s = 0.5f * Mathf.Exp(-t * 22) * (Mathf.Sin(2 * Mathf.PI * 2300 * pitch * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 3550 * pitch * t)
                        + 0.4f * Mathf.Sin(2 * Mathf.PI * 5200 * pitch * t)) + noise * Mathf.Exp(-t * 120) * 0.5f;
                    break;
                case "steel":
                case "electronics":
                    float ring = material == "steel" ? 6f : 14f;
                    s = 0.45f * Mathf.Exp(-t * ring) * (Mathf.Sin(2 * Mathf.PI * 520 * pitch * t) + 0.7f * Mathf.Sin(2 * Mathf.PI * 1337 * pitch * t)
                        + 0.4f * Mathf.Sin(2 * Mathf.PI * 2210 * pitch * t)) + noise * Mathf.Exp(-t * 90) * 0.6f;
                    break;
                case "shatter":
                    float burst = (rng.NextDouble() < 0.02 * Mathf.Exp(-t * 6)) ? 1f : 0f;
                    s = noise * (0.35f * Mathf.Exp(-t * 9) + burst) * 0.8f;
                    break;
                case "paper":
                case "fabric":
                    low += (noise - low) * 0.08f;
                    s = low * Mathf.Exp(-t * 45) * 2.5f;
                    break;
                default:                    // wood
                    low += (noise - low) * 0.25f;
                    s = low * Mathf.Exp(-t * 30) * 1.6f + 0.5f * Mathf.Exp(-t * 25) * Mathf.Sin(2 * Mathf.PI * 170 * pitch * t);
                    break;
            }
            data[i] = Mathf.Clamp(s, -1f, 1f);
        }
        var clip = AudioClip.Create($"Prop_{material}_{(heavy ? "heavy" : "light")}", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
