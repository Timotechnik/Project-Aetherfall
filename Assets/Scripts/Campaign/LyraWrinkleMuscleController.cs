using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Wrinkle + muscle corrective driver for Lyra (PDF parts 7/17). Reads
    /// joint flexion angles from the rig (elbow, knee, shoulder) and drives
    /// authored corrective blendshapes (Wrinkle_*, Muscle_*) proportionally.
    /// Uses bind/rest-space joint angles; no cumulative drift. Blockout:
    /// direct blendshape weighting; pose-space correctives and wrinkle normal
    /// maps remain open gates.
    /// </summary>
    public sealed class LyraWrinkleMuscleController : MonoBehaviour
    {
        private SkinnedMeshRenderer skin;
        private Transform elbowL, elbowR, kneeL, kneeR, shoulderL, shoulderR;
        private Quaternion restElbowL, restElbowR, restKneeL, restKneeR;
        private int[] shapeIdx;
        private string[] shapeNames = {
            "Wrinkle_Forehead", "Wrinkle_Glabella",
            "Muscle_Bicep_L", "Muscle_Bicep_R", "Muscle_Quad_L", "Muscle_Quad_R"
        };

        private void Awake()
        {
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length > 0 && smrs[0].sharedMesh)
            {
                skin = smrs[0];
                shapeIdx = new int[shapeNames.Length];
                for (int i = 0; i < shapeNames.Length; i++)
                    shapeIdx[i] = skin.sharedMesh.GetBlendShapeIndex(shapeNames[i]);
            }
            elbowL = FindBone("LowerArm.Left"); elbowR = FindBone("LowerArm.Right");
            kneeL = FindBone("Calf.Left"); kneeR = FindBone("Calf.Right");
            shoulderL = FindBone("UpperArm.Left"); shoulderR = FindBone("UpperArm.Right");
            if (elbowL) restElbowL = elbowL.localRotation;
            if (elbowR) restElbowR = elbowR.localRotation;
            if (kneeL) restKneeL = kneeL.localRotation;
            if (kneeR) restKneeR = kneeR.localRotation;
        }

        private Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith("." + name)) return t;
            return null;
        }

        private float JointFlex(Transform joint, Quaternion rest)
        {
            if (!joint) return 0f;
            return Quaternion.Angle(rest, joint.localRotation);
        }

        private void LateUpdate()
        {
            if (!skin || skin.sharedMesh.blendShapeCount == 0) return;
            float elbowFlex = Mathf.Max(JointFlex(elbowL, restElbowL), JointFlex(elbowR, restElbowR));
            float kneeFlex = Mathf.Max(JointFlex(kneeL, restKneeL), JointFlex(kneeR, restKneeR));

            // Map flexion to corrective blendshape weights (0..100).
            SetShape(2, Mathf.Clamp01(elbowFlex / 135f) * 100f); // Bicep_L ~ elbow flex
            SetShape(3, Mathf.Clamp01(elbowFlex / 135f) * 100f); // Bicep_R
            SetShape(4, Mathf.Clamp01(kneeFlex / 130f) * 100f);  // Quad_L ~ knee flex
            SetShape(5, Mathf.Clamp01(kneeFlex / 130f) * 100f);  // Quad_R
            // Wrinkles: subtle forehead/glabella tension with strong expressions.
            SetShape(0, Mathf.Clamp01(elbowFlex / 90f) * 20f);
            SetShape(1, Mathf.Clamp01(kneeFlex / 90f) * 20f);
        }

        private void SetShape(int i, float weight)
        {
            if (i >= 0 && i < shapeIdx.Length && shapeIdx[i] >= 0)
                skin.SetBlendShapeWeight(shapeIdx[i], Mathf.Clamp(weight, 0f, 100f));
        }
    }
}
