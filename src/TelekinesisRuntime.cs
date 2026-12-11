using ThunderRoad;
using ThunderRoad.Skill.SpellPower;

namespace ImmersiveGestures
{
    public sealed partial class GestureRuntime
    {
        internal void InitializeTelekinesisBindings()
        {
            string[] keys = { "Telekinesis grab sign", "Telekinesis spin sign", "Telekinesis pull sign", "Telekinesis repel sign" };
            Bindings.ImportTelekinesis(i =>
            {
                if (GameManager.options != null && ModManager.TryGetModData(typeof(GestureScript).Assembly, out ModManager.ModData mod)
                    && GameManager.options.TryGetModOptionParameter(mod.folderName, keys[i], out int index, true)) return (int?)index;
                return null;
            });
            string[] normalKeys = { "Telekinesis grab normal input", "Telekinesis spin normal input", "Telekinesis pull normal input", "Telekinesis repel normal input" };
            Bindings.ImportTelekinesisNormalInputs(i =>
            {
                if (GameManager.options != null && ModManager.TryGetModData(typeof(GestureScript).Assembly, out ModManager.ModData mod)
                    && GameManager.options.TryGetModOptionParameter(mod.folderName, normalKeys[i], out int index, true)) return (int?)index;
                return null;
            });
            ApplyTelekinesisBindings();
        }

        internal void ApplyTelekinesisBindings()
        {
            GestureScript.TKGrab = ActiveTelekinesisSign(Bindings.Get(SpellBindings.TelekinesisIds[0]));
            GestureScript.TKSpin = ActiveTelekinesisSign(Bindings.Get(SpellBindings.TelekinesisIds[1]));
            GestureScript.TKPull = ActiveTelekinesisSign(Bindings.Get(SpellBindings.TelekinesisIds[2]));
            GestureScript.TKRepel = ActiveTelekinesisSign(Bindings.Get(SpellBindings.TelekinesisIds[3]));
            GestureScript.BlockTKGrab = Bindings.Get(SpellBindings.TelekinesisIds[0]).BlockNormalInput;
            GestureScript.BlockTKSpin = Bindings.Get(SpellBindings.TelekinesisIds[1]).BlockNormalInput;
            GestureScript.BlockTKPull = Bindings.Get(SpellBindings.TelekinesisIds[2]).BlockNormalInput;
            GestureScript.BlockTKRepel = Bindings.Get(SpellBindings.TelekinesisIds[3]).BlockNormalInput;
            for(int i=0;i<4;i++) tkRules[i]=Bindings.Get(SpellBindings.TelekinesisIds[i]).Copy();
            ResetTelekinesis();
        }

        private readonly TelekinesisFingerGesture[] tkGestures = { new TelekinesisFingerGesture(), new TelekinesisFingerGesture() };
        private readonly SpellTelekinesis[] tkOwned = new SpellTelekinesis[2];
        private readonly Handle[] tkHandles = new Handle[2];
        private readonly SpellTelekinesis[] tkDriven = new SpellTelekinesis[2];
        private readonly Handle[] tkDrivenHandles = new Handle[2];
        private readonly bool[] tkSpinOwned = new bool[2];
        private readonly SpellBinding[] tkRules = new SpellBinding[4];
        private static int ActiveTelekinesisSign(SpellBinding rule) => rule.Sign >= 0 && (rule.Sign | rule.ExtendedSign) != 0 ? rule.Sign : -1;
        private bool tkConfigured;
        private int tkGrab, tkSpin, tkPull, tkRepel;

        internal bool OwnsTelekinesis(Side side)
        {
            int i = side == Side.Left ? 0 : 1;
            return tkOwned[i] != null && tkHandles[i] && tkOwned[i].catchedHandle == tkHandles[i];
        }
        private bool TelekinesisClaims(Side side) => OwnsTelekinesis(side) || tkGestures[side == Side.Left ? 0 : 1].Capturing;
        internal bool DrivesTelekinesis(Side side, bool spin = false)
        {
            int i = side == Side.Left ? 0 : 1;
            return tkDriven[i] != null && tkDrivenHandles[i] && tkDriven[i].catchedHandle == tkDrivenHandles[i]
                && (!spin || tkSpinOwned[i]);
        }

        private void UpdateTelekinesis(Side side, bool blocked, float dt)
        {
            int i = side == Side.Left ? 0 : 1;
            if (!tkConfigured || tkGrab != GestureScript.TKGrab || tkSpin != GestureScript.TKSpin
                || tkPull != GestureScript.TKPull || tkRepel != GestureScript.TKRepel)
            {
                ResetTelekinesis(); tkConfigured = true;
                tkGrab = GestureScript.TKGrab; tkSpin = GestureScript.TKSpin;
                tkPull = GestureScript.TKPull; tkRepel = GestureScript.TKRepel;
            }
            RagdollHand hand = Player.local.GetHand(side)?.ragdollHand;
            SpellTelekinesis tk = hand?.caster?.telekinesis;
            Pointer pointer = Pointer.GetPointer(side);
            if (tkOwned[i] != null && (tkOwned[i] != tk || tkOwned[i].catchedHandle != tkHandles[i])) ResetTelekinesis(i);
            if (tkDriven[i] != null && (tkDriven[i] != tk || tkDriven[i].catchedHandle != tkDrivenHandles[i])) ResetTelekinesis(i);
            if (!hand || PlayerControl.GetHand(side) == null || tk == null || !tk.enabled || blocked || hand.grabbedHandle || hand.climb.isGripping
                || hand.caster.isFiring || hand.caster.isMerging || (pointer && pointer.isPointingUI))
            { ResetTelekinesis(i); return; }
            HandSample sample = Sample(side);
            // A TK-held object deliberately makes ordinary spell gestures unavailable.
            // TK signs must still be sampled while that same object is held.
            sample.Available = true;
            TKCommands commands = tkGestures[i].Step(sample, PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking,
                tk.catchedHandle, tk.targetHandle, tkRules, dt);
            if ((commands & TKCommands.Release)!=0) { ResetTelekinesis(i); return; }
            if ((commands & TKCommands.Grab)!=0 && !tk.catchedHandle)
                if (PlayerControl.local.TelekinesisGrab(side)) { tkOwned[i]=tk;tkHandles[i]=tk.catchedHandle; }
            if (!tk.catchedHandle) { StopTelekinesisMotion(i);return; }
            if((commands&TKCommands.StopSpin)!=0 && tk.spinMode){tk.SetSpinMode(false);tkSpinOwned[i]=false;}
            bool spin=(commands&TKCommands.Spin)!=0, pull=(commands&TKCommands.Pull)!=0, repel=(commands&TKCommands.Repel)!=0;
            if(!spin&&!pull&&!repel){StopTelekinesisMotion(i);return;}
            tkDriven[i]=tk;tkDrivenHandles[i]=tk.catchedHandle;
            if(spin){if(!tk.spinMode){tk.SetSpinMode(true);tkSpinOwned[i]=tk.spinMode;}}
            else if(tkSpinOwned[i]){if(tk.spinMode)tk.SetSpinMode(false);tkSpinOwned[i]=false;}
            PlayerControl.local.TelekinesisPull(side,pull?1:0);
            PlayerControl.local.TelekinesisRepel(side,repel?1:0);
        }

        private void StopTelekinesisMotion(int i)
        {
            SpellTelekinesis tk = tkDriven[i];
            if (tk != null && tkDrivenHandles[i] && tk.catchedHandle == tkDrivenHandles[i])
            {
                tk.pullSpeed = tk.repelSpeed = 0;
                if (tkSpinOwned[i] && tk.spinMode) tk.SetSpinMode(false);
            }
            tkDriven[i] = null; tkDrivenHandles[i] = null; tkSpinOwned[i] = false;
        }

        private void ResetTelekinesis(int i)
        {
            StopTelekinesisMotion(i);
            if (tkOwned[i] != null && tkHandles[i] && tkOwned[i].catchedHandle == tkHandles[i])
            {
                // The native API ignores the first release immediately after a
                // catch. Retry only our handle if that guard consumed the call.
                if (!tkOwned[i].TryRelease() && tkOwned[i].catchedHandle == tkHandles[i]) tkOwned[i].TryRelease();
            }
            tkOwned[i] = null; tkHandles[i] = null; tkGestures[i].Reset();
        }
        private void ResetTelekinesis() { ResetTelekinesis(0); ResetTelekinesis(1); }
    }
}
