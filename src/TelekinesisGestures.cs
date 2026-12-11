using System;
namespace ImmersiveGestures
{
    [Flags] public enum TKCommands { None=0, Grab=1, Spin=2, Pull=4, Repel=8, Release=16, StopSpin=32 }
    public sealed class TelekinesisFingerGesture
    {
        private readonly float[] elapsed=new float[5];
        private float releaseGap;
        public bool Capturing => elapsed[0]>0;
        public static bool Matches(HandSample hand, SpellBinding rule)
        {
            if(rule==null || rule.Sign<0 || (rule.Sign|rule.ExtendedSign)==0) return false;
            for(int i=0;i<5;i++) {
                int bit=1<<i;if(((rule.Sign|rule.ExtendedSign)&bit)==0)continue;
                float value=i==0?hand.Little:i==1?hand.Ring:i==2?hand.Middle:i==3?hand.Index:hand.Thumb;
                if(!(value>=0&&value<=1))return false;
                if((rule.Sign&bit)!=0 && value<=.7f)return false;
                if((rule.ExtendedSign&bit)!=0 && value>=.35f)return false;
            }
            return true;
        }
        public TKCommands Step(HandSample hand,bool tracking,bool held,bool target,SpellBinding[] rules,float dt)
        {
            if(!tracking||!hand.Available||!(dt>0&&dt<=.2f)){Reset();return TKCommands.Release;}
            bool grab=Matches(hand,rules[0]);
            if(!held && (!target || hand.ArmDirection.Z<=.35f || hand.Palm.Z<=.65f || float.IsNaN(hand.ArmDirection.Z)||float.IsNaN(hand.Palm.Z)))grab=false;
            releaseGap=grab?0:releaseGap+dt;
            TKCommands commands=TKCommands.None;
            for(int i=0;i<4;i++) {
                bool match=i==0?grab:held&&Matches(hand,rules[i]);
                elapsed[i]=match?elapsed[i]+dt:0;
                if(elapsed[i]>=.5f)commands|=(TKCommands)(1<<i);
            }
            if(held && rules[1].Sign>=0 && (rules[1].Sign|rules[1].ExtendedSign)!=0) {
                bool opposite=true;
                for(int f=0;f<5;f++) {
                    int bit=1<<f;float value=f==0?hand.Little:f==1?hand.Ring:f==2?hand.Middle:f==3?hand.Index:hand.Thumb;
                    if((rules[1].Sign&bit)!=0 && !(value>=0&&value<.35f))opposite=false;
                    if((rules[1].ExtendedSign&bit)!=0 && !(value>.7f&&value<=1))opposite=false;
                }
                elapsed[4]=opposite?elapsed[4]+dt:0;if(elapsed[4]>=.5f)commands|=TKCommands.StopSpin;
            } else elapsed[4]=0;
            if(held && rules[0].Sign>=0 && (rules[0].Sign|rules[0].ExtendedSign)!=0 && releaseGap>.2f)commands|=TKCommands.Release;
            return commands;
        }
        public void Reset(){Array.Clear(elapsed,0,elapsed.Length);releaseGap=0;}
    }
}
