using System.Collections.Generic;
using UnityEngine;

namespace Aetherfall.Campaign
{
    [DisallowMultipleComponent]
    public sealed class LyraRagdoll : MonoBehaviour
    {
        private readonly List<Rigidbody> bodies = new List<Rigidbody>();
        private readonly List<Collider> shapes = new List<Collider>();
        private readonly List<CharacterJoint> joints = new List<CharacterJoint>();
        public bool Active { get; private set; }
        public bool Ready => bodies.Count >= 11;
        public Rigidbody Pelvis { get; private set; }

        public bool Configure(Transform hips, Transform chest, Transform head,
            Transform upperL, Transform lowerL, Transform handL, Transform upperR, Transform lowerR, Transform handR,
            Transform thighL, Transform calfL, Transform footL, Transform thighR, Transform calfR, Transform footR)
        {
            if (Ready) return true;
            Transform[] bones = { hips, chest, head, upperL, lowerL, upperR, lowerR, thighL, calfL, thighR, calfR };
            foreach (var bone in bones)
                if (!bone || bone.GetComponent<Rigidbody>() || bone.GetComponent<Collider>()) return false;
            Pelvis = Add(hips, chest, 12f, .12f, null, 25f);
            var torso = Add(chest, head, 18f, .13f, Pelvis, 25f);
            Add(head, null, 5f, .09f, torso, 35f);
            var armL = Add(upperL, lowerL, 2.5f, .045f, torso, 75f);
            Add(lowerL, handL, 1.5f, .035f, armL, 65f);
            var armR = Add(upperR, lowerR, 2.5f, .045f, torso, 75f);
            Add(lowerR, handR, 1.5f, .035f, armR, 65f);
            var legL = Add(thighL, calfL, 7f, .07f, Pelvis, 55f);
            Add(calfL, footL, 4f, .05f, legL, 55f);
            var legR = Add(thighR, calfR, 7f, .07f, Pelvis, 55f);
            Add(calfR, footR, 4f, .05f, legR, 55f);
            for (int i=0;i<shapes.Count;i++)
                for(int j=i+1;j<shapes.Count;j++) Physics.IgnoreCollision(shapes[i],shapes[j],true);
            return Ready;
        }

        private Rigidbody Add(Transform bone, Transform end, float mass, float radius, Rigidbody parent, float limit)
        {
            var body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass=mass; body.isKinematic=true; body.useGravity=false;
            var shape=bone.gameObject.AddComponent<CapsuleCollider>();
            Vector3 local=end ? bone.InverseTransformPoint(end.position) : Vector3.up*.12f;
            float scale=Mathf.Max(.001f,Mathf.Abs(bone.lossyScale.x));
            shape.radius=radius/scale;
            shape.direction=Mathf.Abs(local.x)>Mathf.Abs(local.y) && Mathf.Abs(local.x)>Mathf.Abs(local.z)?0:Mathf.Abs(local.z)>Mathf.Abs(local.y)?2:1;
            shape.center=local*.5f; shape.height=Mathf.Max(shape.radius*2f,local.magnitude+shape.radius);
            shape.enabled=false;
            bodies.Add(body); shapes.Add(shape);
            if(parent)
            {
                var joint=bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody=parent; joint.enableCollision=false;
                joint.lowTwistLimit=new SoftJointLimit{limit=-limit*.5f};
                joint.highTwistLimit=new SoftJointLimit{limit=limit*.5f};
                joint.swing1Limit=new SoftJointLimit{limit=limit};
                joint.swing2Limit=new SoftJointLimit{limit=limit*.5f};
                joint.enableProjection=true;
                joints.Add(joint);
            }
            return body;
        }

        public bool Begin(Vector3 velocity)
        {
            if(!Ready || Active)return false;
            Active=true;
            for(int i=0;i<bodies.Count;i++)
            {
                shapes[i].enabled=true; bodies[i].isKinematic=false; bodies[i].useGravity=true;
                bodies[i].velocity=Vector3.ClampMagnitude(velocity,12f);
                bodies[i].angularVelocity=Vector3.zero;
            }
            return true;
        }

        public void Stop()
        {
            foreach(var body in bodies) if(body){body.isKinematic=true;body.useGravity=false;}
            foreach(var shape in shapes) if(shape)shape.enabled=false;
            Active=false;
        }
        private void OnDisable()=>Stop();
    }
}
