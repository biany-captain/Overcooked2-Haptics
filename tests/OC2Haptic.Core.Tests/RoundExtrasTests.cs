using System;
using System.Collections.Generic;
using OC2Haptic.Core;

internal static class RoundExtrasTests
{
    internal static void Add(Dictionary<string,Action> tests)
    {
        tests.Add("round extras sparse native countdown fires each threshold once", Countdown);
        tests.Add("round extras skipped samples coalesce and add time never rearms old cues", Skipped);
        tests.Add("round extras blocked invalid and replacement clocks baseline without replay", Baseline);
        tests.Add("round extras natural positive finish is one shot and aborts stay silent", Finish);
        tests.Add("round extras exact waves and bound team routing preserve reminder priority", Waves);
        tests.Add("round extras light profile preserves source star rhythm and long negatives", Light);
        tests.Add("round extras reminders profile filters motors without changing reference pulse", Reminders);
        tests.Add("round extras direction preserves gaps timing frequency body and bounded output", Direction);
    }
    private static void Check(bool value){if(!value)throw new Exception("Round extras contract failed");}
    private static void Near(float expected,float actual){Check(Math.Abs(expected-actual)<.0001);}
    private static void Countdown()
    {
        var t=new RoundCueTracker();Check(!t.Observe(1,12,true).HasValue);
        foreach(int at in new[]{10,5,3,2,1})
        {Check(t.Observe(1,at,true)==at);Check(!t.Observe(1,at-.01,true).HasValue);}
        Check(!t.Observe(1,0,true).HasValue);
    }
    private static void Skipped()
    {
        var t=new RoundCueTracker();t.Observe(1,12,true);
        Check(t.Observe(1,2.8,true)==3);t.Observe(1,20,true);
        Check(!t.Observe(1,10,true).HasValue);Check(!t.Observe(1,5,true).HasValue);
        Check(t.Observe(1,1.9,true)==2);Check(!t.Observe(1,0,true).HasValue);
    }
    private static void Baseline()
    {
        var t=new RoundCueTracker();Check(!t.Observe(1,4.8,true).HasValue);
        t.Observe(1,3.1,false);Check(!t.Observe(1,2.9,true).HasValue);
        Check(t.Observe(1,2,true)==2);t.Observe(1,double.NaN,true);
        Check(!t.Observe(1,1,true).HasValue);Check(!t.Observe(2,1,true).HasValue);
        t.Reset();Check(!t.Complete(2,0,3,true,true));
    }
    private static void Finish()
    {
        var t=new RoundCueTracker();t.Observe(1,12,true);
        Check(!t.Complete(1,5,3,true,true));Check(!t.Complete(1,0,3,true,true));
        t.Reset();t.Observe(1,12,true);Check(!t.Complete(1,0,0,true,true));
        t.Reset();t.Observe(1,12,true);Check(!t.Complete(1,0,3,false,true));
        t.Reset();t.Observe(1,12,true);Check(!t.Complete(1,0,3,true,false));
        t.Reset();t.Observe(1,12,true);Check(t.Complete(1,0,3,true,true));
        Check(!t.Complete(1,0,3,true,true));
        t.Reset();t.Observe(1,12,true);Check(!t.Complete(1,0,3,true,true,sameFrameStar:true));
    }
    private static void Waves()
    {
        var countdown=EventFeedback.For(GameEventType.RoundCountdown);
        Check(countdown.Pattern.TotalDurationMs==80);Near(.20f,countdown.Pattern.SegmentAt(0).Left);
        Near(0,countdown.Pattern.SegmentAt(0).Right);
        var done=EventFeedback.For(GameEventType.RoundCompleted);
        Check(done.Pattern.TotalDurationMs==340 && done.Pattern.Count==5);
        Check(countdown.Priority<EventFeedback.For(GameEventType.OrderWarning).Priority && done.Priority<86);
        var e=new GameEvent(GameEventType.RoundCompleted,EventScope.LocalTeam,0,0,0,1,true,false,EventConfidence.ConfirmedState,"native",0,0);
        Check(PersonalFeedbackPolicy.AllowsAutomatic(e) && EventRouter.Resolve(e,new ControllerBinding(0,2))==2);
        Check(EventRouter.Resolve(e,new ControllerBinding(1,2))==-1);
    }
    private static void Light()
    {
        var source=new HapticPattern(new HapticSegment(.2f,.4f,100),new HapticSegment(0,0,80),new HapticSegment(0,.3f,60));
        var light=HapticPresentation.Apply(GameEventType.CatchSuccess,source,HapticPreset.Light,HapticSide.Center);
        Check(light.TotalDurationMs==180 && source.TotalDurationMs==240);Near(.28f,light.SegmentAt(0).Right);
        var star=HapticPresentation.Apply(GameEventType.StarMilestone4,source,HapticPreset.Light,HapticSide.Center);
        Check(star.TotalDurationMs==240);Near(.14f,star.SegmentAt(0).Left);
        foreach(var type in new[]{GameEventType.DeliveryFailure,GameEventType.OrderExpired,GameEventType.FireStart,GameEventType.TestPulse})
            Check(object.ReferenceEquals(source,HapticPresentation.Apply(type,source,HapticPreset.Light,HapticSide.Center)));
        Check(object.ReferenceEquals(source,HapticPresentation.Apply(GameEventType.CatchSuccess,source,HapticPreset.Standard,HapticSide.Center)));
    }
    private static void Reminders()
    {
        foreach(GameEventType type in Enum.GetValues(typeof(GameEventType)))
        {
            bool keep=type==GameEventType.DeliveryFailure || type==GameEventType.OrderExpired || GameEventTypes.UsesWarningSwitch(type) ||
                type==GameEventType.RoundCountdown || type==GameEventType.TestPulse;
            var p=EventFeedback.For(type).Pattern;
            Check((HapticPresentation.Apply(type,p,HapticPreset.RemindersOnly,HapticSide.Center)!=null)==keep);
        }
    }
    private static void Direction()
    {
        var p=HapticPattern.Extended(new HapticSegment(.6f,0,450),new HapticSegment(0,0,80),new HapticSegment(.4f,.15f,100));
        var left=HapticPresentation.Apply(GameEventType.FireStart,p,HapticPreset.Standard,HapticSide.Left);
        var right=HapticPresentation.Apply(GameEventType.FireStart,p,HapticPreset.Standard,HapticSide.Right);
        Near(.72f,left.SegmentAt(0).Left);Near(.48f,right.SegmentAt(0).Left);
        Near(.08f,left.SegmentAt(0).Right);Near(.12f,right.SegmentAt(0).Right);
        Check(left.TotalDurationMs==p.TotalDurationMs && right.SegmentAt(1).Left==0 && right.SegmentAt(1).Right==0);
        Check(object.ReferenceEquals(p,HapticPresentation.Apply(GameEventType.FireReminder,p,HapticPreset.Standard,HapticSide.Right)));
        Check(HapticPresentation.SideOf(.02f)==HapticSide.Center && HapticPresentation.SideOf(float.NaN)==HapticSide.Center);
        Check(HapticPresentation.SideOf(-.2f)==HapticSide.Left && HapticPresentation.SideOf(.2f)==HapticSide.Right);
    }
}
