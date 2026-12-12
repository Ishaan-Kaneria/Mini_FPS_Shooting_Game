using UnityEngine;

/// <summary>
/// One finish shared by several building types (his brief 2026-12-11): the checkout sign that a kirana, a pharmacy and a
/// hardware shop all show. A type's slot can point here instead of holding its own default, so one change reaches every
/// trade at once; an address can still override the slot for itself alone.
/// </summary>
[CreateAssetMenu(menuName = "FPSKit/Shared Finish", fileName = "SharedFinish")]
public class SharedFinish : ScriptableObject
{
    [Tooltip("Stable id, e.g. kesar.sign.checkout. Never rename one in use.")]
    public string finishId;
    public Material material;
    [Tooltip("Text for a sign slot (shown by a TextMesh named <slot>_Text); empty for a plain finish.")]
    [TextArea] public string text = "";
}
