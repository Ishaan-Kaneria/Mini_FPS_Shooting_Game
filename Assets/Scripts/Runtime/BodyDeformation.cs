using System.Collections.Generic;
using UnityEngine;

/// <summary>Blender-authored limb volume and persistent injury shapes for the Grunt pilot.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public class BodyDeformation : MonoBehaviour
{
    readonly BodyPart[] Parts = { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };
    sealed class Binding
    {
        public SkinnedMeshRenderer renderer;
        public readonly int[] damage = new int[4];
        public readonly int[] flex = new int[4];
    }
    readonly List<Binding> _bindings = new List<Binding>();
    EnemyWounds _wounds;
    Animator _animator;

    void Awake()
    {
        _wounds = GetComponent<EnemyWounds>();
        _animator = GetComponentInChildren<Animator>();
        foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string source = renderer.name == "Outfit_Hands" ? "Human_Body"
                : renderer.name == "Outfit_Shirt" ? "Outfit_Worksuit" : "";
            if (source.Length == 0 || renderer.sharedMesh == null) continue;
            var mesh = Resources.Load<Mesh>("BodyDamage/" + source);
            if (mesh == null || mesh.vertexCount != renderer.sharedMesh.vertexCount) continue;
            renderer.sharedMesh = mesh;
            renderer.quality = SkinQuality.Bone4;
            var binding = new Binding { renderer = renderer };
            for (int i = 0; i < Parts.Length; i++)
            {
                binding.damage[i] = mesh.GetBlendShapeIndex("Damage_" + Parts[i]);
                binding.flex[i] = mesh.GetBlendShapeIndex("Flex_" + Parts[i]);
            }
            _bindings.Add(binding);
        }
    }

    void LateUpdate()
    {
        if (_wounds == null || _animator == null || !_animator.isHuman) return;
        for (int part = 0; part < Parts.Length; part++)
        {
            bool arm = part < 2;
            bool left = part % 2 == 0;
            var upper = _animator.GetBoneTransform(arm
                ? (left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm)
                : (left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg));
            var lower = _animator.GetBoneTransform(arm
                ? (left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm)
                : (left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg));
            var end = _animator.GetBoneTransform(arm
                ? (left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand)
                : (left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot));
            float bend = upper != null && lower != null && end != null
                ? Vector3.Angle(lower.position - upper.position, end.position - lower.position) : 0f;
            foreach (var binding in _bindings)
            {
                if (binding.renderer == null) continue;
                Set(binding.renderer, binding.damage[part], _wounds.Severity(Parts[part]) * 100f);
                Set(binding.renderer, binding.flex[part], Mathf.InverseLerp(15f, 110f, bend) * 100f);
            }
        }
    }

    static void Set(SkinnedMeshRenderer renderer, int index, float weight)
    {
        if (index >= 0) renderer.SetBlendShapeWeight(index, weight);
    }
}
