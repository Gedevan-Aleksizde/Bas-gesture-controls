using System;
using System.Linq;
using System.IO;
using ImmersiveGestures;
internal static partial class GestureTests {
 private static HandSample SignHand(int mask) {
  var h=Hand(0,-.3f,.08f);h.ArmDirection=h.Palm=new V3(0,0,1);
  h.Little=(mask&1)!=0?1:0;h.Ring=(mask&2)!=0?1:0;h.Middle=(mask&4)!=0?1:0;h.Index=(mask&8)!=0?1:0;h.Thumb=(mask&16)!=0?1:0;return h;
 }
 private static SpellBinding[] TKRules()=>SpellBindings.TelekinesisIds.Select(SpellBindings.Default).ToArray();
 private static void TelekinesisTests() {
 Test("TK empty grab rule leaves other held-object actions available",()=>{
  var rules=TKRules();rules[0].Sign=rules[0].ExtendedSign=0;
  var g=new TelekinesisFingerGesture();TKCommands result=0;
  for(int i=0;i<6;i++)result=g.Step(SignHand(8),true,true,false,rules,.1f);
  Check((result&TKCommands.Release)==0&&(result&TKCommands.Pull)!=0,"Empty grab rule released or blocked other actions");
 });
 Test("TK defaults use independent bent and extended fingers",()=>{
  var rules=TKRules();Check(rules[0].Sign==7&&rules[1].ExtendedSign==16&&rules[2].Sign==8&&rules[3].ExtendedSign==8,"Wrong defaults");
  var h=SignHand(7);h.Index=h.Thumb=.5f;Check(TelekinesisFingerGesture.Matches(h,rules[0]),"Unspecified fingers prevent grabbing");
  h.Middle=.5f;Check(!TelekinesisFingerGesture.Matches(h,rules[0]),"Uncertain required finger grabbed");
 });
 Test("TK grab requires target tracking and forward acquisition",()=>{
  var rules=TKRules();var g=new TelekinesisFingerGesture();var h=SignHand(7);
  for(int i=0;i<4;i++)Check(g.Step(h,true,false,true,rules,.1f)==TKCommands.None,"Early grab");
  Check(g.Step(h,true,false,true,rules,.1f)==TKCommands.Grab,"Grab did not acquire");
  g.Reset();h.Palm=new V3(0,0,-1);for(int i=0;i<6;i++)Check(g.Step(h,true,false,true,rules,.1f)==TKCommands.None,"Backward hand grabbed");
  h=SignHand(7);for(int i=0;i<6;i++)Check(g.Step(h,true,false,false,rules,.1f)==TKCommands.None,"No-target grab");
  Check(g.Step(h,false,true,true,rules,.1f)==TKCommands.Release,"Lost tracking retained control");
 });
 Test("TK spin and pull coexist while required grip remains held",()=>{
  var g=new TelekinesisFingerGesture();var rules=TKRules();var h=SignHand(15);h.Palm=h.ArmDirection=new V3(0,-1,0);
  TKCommands result=0;for(int i=0;i<6;i++)result=g.Step(h,true,true,false,rules,.1f);
  Check((result&(TKCommands.Grab|TKCommands.Spin|TKCommands.Pull))==(TKCommands.Grab|TKCommands.Spin|TKCommands.Pull),"Simultaneous spin and pull failed");
  h.Index=0;result=g.Step(h,true,true,false,rules,.1f);Check((result&TKCommands.Spin)!=0&&(result&TKCommands.Pull)==0,"Direction change stopped rotation or kept pulling");
  for(int i=0;i<5;i++)result=g.Step(h,true,true,false,rules,.1f);
  Check((result&TKCommands.Repel)!=0&&(result&TKCommands.Spin)!=0,"Simultaneous spin and repel failed");
  h.Thumb=1;for(int i=0;i<6;i++)result=g.Step(h,true,true,false,rules,.1f);
  Check((result&TKCommands.StopSpin)!=0&&(result&TKCommands.Spin)==0&&(result&TKCommands.Repel)!=0,"Thumb did not stop rotation independently");
 });
 Test("TK release grace does not depend on unrelated finger transitions",()=>{
  var rules=TKRules();var g=new TelekinesisFingerGesture();var h=SignHand(7);h.Thumb=h.Index=.5f;
  for(int i=0;i<10;i++)Check((g.Step(h,true,true,false,rules,.1f)&TKCommands.Release)==0,"Unspecified finger released grip");
  h.Little=0;Check((g.Step(h,true,true,false,rules,.1f)&TKCommands.Release)==0,"Grip release has no grace");
  g.Step(h,true,true,false,rules,.1f);Check((g.Step(h,true,true,false,rules,.01f)&TKCommands.Release)!=0,"Missing grip did not release");
 });
 Test("TK stability is independent at common VR frame rates",()=>{
  foreach(int rate in new[]{72,90,120,144}){
   var g=new TelekinesisFingerGesture();var rules=TKRules();TKCommands c=0;for(int i=0;i<=rate*.6f;i++)c=g.Step(SignHand(15),true,true,true,rules,1f/rate);
   Check((c&(TKCommands.Grab|TKCommands.Spin|TKCommands.Pull))==(TKCommands.Grab|TKCommands.Spin|TKCommands.Pull),"Frame rate changed simultaneous actions");
  }
 });
 Test("TK rules can overlap and contradictory finger requirements are rejected",()=>{
  var store=new SpellBindings();var b=store.Get("$TKSpin").Copy();b.Sign=7;b.ExtendedSign=0;
  Check(store.Assign(b,SpellBindings.TelekinesisIds),"Overlap was rejected");b.ExtendedSign=1;
  Check(!store.Assign(b,SpellBindings.TelekinesisIds),"Contradictory finger accepted");
 });
 Test("TK old defaults migrate and custom exact signs retain their meaning",()=>{
  var store=new SpellBindings();int[] old={0,22,15,23};for(int i=0;i<4;i++)store.Items.Add(new SpellBinding{SpellId=SpellBindings.TelekinesisIds[i],Sign=old[i]});
  for(int i=0;i<4;i++){var b=store.Get(SpellBindings.TelekinesisIds[i]);var d=SpellBindings.Default(b.SpellId);Check(b.Sign==d.Sign&&b.ExtendedSign==d.ExtendedSign,"Old default did not migrate");}
  var custom=new SpellBindings();custom.Items.Add(new SpellBinding{SpellId="$TKSpin",Sign=7});var rule=custom.Get("$TKSpin");
  Check(rule.Sign==7&&rule.ExtendedSign==24&&rule.FingerRulesConfigured,"Custom full sign lost its extended fingers");
 });
 Test("TK extended conditions survive save reload and copies",()=>{
  string path=Path.Combine(Path.GetTempPath(),"tk-rules-"+Guid.NewGuid()+".xml");
  try{var store=new SpellBindings();var d=store.Get("$TKSpin").Copy();d.ExtendedSign=8;Check(store.Assign(d,SpellBindings.TelekinesisIds),"Save setup failed");store.Save(path);var loaded=SpellBindings.Load(path).Get("$TKSpin");Check(loaded.ExtendedSign==8&&loaded.FingerRulesConfigured,"Extended condition lost on reload");}finally{if(File.Exists(path))File.Delete(path);}
 });
 Test("TK rule icons distinguish ignored extended and bent fingers",()=>{
  var icon=GestureIconGeometry.HandRules(7,16);
  Check(icon.Any(p=>p.Finger==4&&p.Tone==1),"Ignored index is not grey");Check(icon.Any(p=>p.Finger==5&&p.Tone==0),"Extended thumb is not highlighted");Check(icon.Any(p=>p.Finger==1&&p.Tone==2),"Bent little finger is not highlighted");
 });
 }
}
