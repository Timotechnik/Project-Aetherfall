using System;

namespace Aetherfall.Campaign
{
    // Independent of Unity; the same timing and constraints drive the physical
    // player, skinned characters and civilian hand/object actions.
    public static class HumanMotionRules
    {
        public const float RollDuration = .84f;
        public const float SoftImpact = 4.5f;
        public const float HardImpact = 8.5f;
        public static float Unit(float value) => Math.Max(0f, Math.Min(1f, value));
        public static float Smooth(float value)
        {
            float x=Unit(value);return x*x*(3f-2f*x);
        }
        public static float Envelope(float t,float fadeIn,float fadeOut) =>
            Smooth(t/Math.Max(.001f,fadeIn))*Smooth((1f-t)/Math.Max(.001f,fadeOut));
        public static bool CanRoll(bool grounded,bool dry,bool boost,bool crouchPressed,bool aiming,bool carrying,
            float moveSquared,float energy) =>
            grounded&&dry&&boost&&crouchPressed&&!aiming&&!carrying&&moveSquared>.16f&&energy>=12f;
        public static float RollTuck(float t) => Envelope(t,.16f,.22f);
        public static float RollTurn(float t) => 360f*Smooth((t-.13f)/.72f);
        // Metres per second, integrated by the existing character controller.
        public static float RollSpeed(float t) => 2.2f+3.8f*Envelope(t,.20f,.38f);
        public static float Impact(float downwardSpeed)
        {
            if(float.IsNaN(downwardSpeed)||float.IsInfinity(downwardSpeed))return 0f;
            return Unit((downwardSpeed-SoftImpact)/(HardImpact-SoftImpact));
        }
        public static float RecoveryDuration(float impact) => impact<=0f?0f:.19f+.48f*Unit(impact)+1.65f*Smooth((impact-.65f)/.35f);
        public static float FallDepth(float t,float impact) => Smooth((impact-.65f)/.35f)*Envelope(t,.18f,.42f);
        public static float GetUpSupport(float t,float impact) => Smooth((impact-.65f)/.35f)*Envelope((t-.18f)/.72f,.24f,.30f);
        public static float LandingCompression(float t,float impact) =>
            Unit(impact)*Envelope(t,.14f,.70f);
        // Reach, close, lift, work/hold, return, open, withdraw. The object can
        // move only during the contact interval of this continuous motion.
        public static float ReachAmount(float t) => Envelope(t,.22f,.16f);
        public static float GripAmount(float t) => Smooth((t-.18f)/.08f)*Smooth((.88f-t)/.10f);
        public static float CarryAmount(float t) => Smooth((t-.27f)/.15f)*Smooth((.78f-t)/.18f);
        public static bool Contact(float t) => t>=.26f&&t<=.78f;
        // Physical two-handed lifts are distinct from the kinetic glove.
        public const float MaxPhysicalCarryMass = 25f;
        public static bool CanPhysicalCarry(float mass) => !float.IsNaN(mass)&&mass>0f&&mass<=MaxPhysicalCarryMass;
        public static float LiftDuration(float mass) => .85f+1.15f*Unit(mass/MaxPhysicalCarryMass);
        public static float LiftSquat(float phase,float mass) => Envelope(phase,.32f,.48f)*(.55f+.45f*Unit(mass/MaxPhysicalCarryMass));
        public static float LiftHeight(float phase) => Smooth((phase-.35f)/.65f);
        public static float PhysicalCarrySpeed(float mass) => 1f-.45f*Unit(mass/MaxPhysicalCarryMass);
        public static float PhysicalGrip(float phase) => Smooth((phase-.20f)/.15f);

    }

    // One finite timeline; no accumulating physics or pose drift. A bump or a
    // ledge aborts a roll, a genuine ground contact starts recovery.
    public sealed class HumanMotionState
    {
        public bool Rolling { get; private set; }
        public float RollPhase { get; private set; }
        public float ImpactStrength { get; private set; }
        public float RecoveryPhase { get; private set; }=1f;
        public bool Recovering => RecoveryPhase<1f;
        public bool Locked => Rolling||(Recovering&&ImpactStrength>.65f&&RecoveryPhase<.85f);
        public bool BeginRoll()
        {
            if(Rolling||Recovering)return false;
            Rolling=true;RollPhase=0f;return true;
        }
        public void Advance(float dt)
        {
            if(float.IsNaN(dt)||float.IsInfinity(dt)||dt<=0f)return;
            if(Rolling){RollPhase=HumanMotionRules.Unit(RollPhase+dt/HumanMotionRules.RollDuration);if(RollPhase>=1f)Rolling=false;}
            if(Recovering)
            {
                RecoveryPhase=HumanMotionRules.Unit(RecoveryPhase+dt/Math.Max(.001f,HumanMotionRules.RecoveryDuration(ImpactStrength)));
                if(!Recovering)ImpactStrength=0f;
            }
        }
        public void EndRoll(){Rolling=false;RollPhase=1f;}
        public void Land(float downwardSpeed)
        {
            EndRoll();
            ImpactStrength=HumanMotionRules.Impact(downwardSpeed);
            RecoveryPhase=ImpactStrength>0f?0f:1f;
        }
        public void Reset(){EndRoll();ImpactStrength=0f;RecoveryPhase=1f;}
    }
}
