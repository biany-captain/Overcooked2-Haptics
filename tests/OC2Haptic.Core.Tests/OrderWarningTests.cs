using System;
using System.Collections.Generic;
using OC2Haptic.Core;

internal static class OrderWarningTests
{
    internal static void Add(Dictionary<string,Action> tests)
    {
        tests.Add("order warning crosses five seconds once and never rearms on timer recovery", Crossing);
        tests.Add("order warning initial late and invalid clock readings baseline silently", Baseline);
        tests.Add("order warning suppressed and disabled crossings never replay", Suppression);
        tests.Add("order warning multiple orders choose urgent and drop cooldown backlog", Multiple);
        tests.Add("order warning removal expiry reset and reused GUI order retire identities", Removal);
        tests.Add("order warning source team replacement and suspend cannot reuse a receipt", Replacement);
        tests.Add("order warning real output has two scaled high channel pulses and stops", Wave);
        tests.Add("order warning cannot interrupt star music or star and fire motor priority", Priority);
        tests.Add("order warning merged feature cancels motors while preserving music and previews", Feature);
        tests.Add("order warning removed queued event and unknown team never reach motors", QueueAndRouting);
        tests.Add("order warning suspended queue stays invalid after a fresh baseline", SuspendedQueue);
        tests.Add("order warning recovery baseline never compares against blocked clock samples", RecoveryBaseline);
        tests.Add("order warning source suppression retires queued receipt before recovery", SuppressedReceipt);
        tests.Add("order warning live GUI replacement retires old source and preserves other team", LiveReplacement);
        tests.Add("order warning invalid replacement registration retires known source", InvalidRegistration);
    }
    private static void Check(bool value){if(!value)throw new Exception("Order warning contract failed");}
    private static OrderWarningTracker Tracker(Action<int> cancel)
    {var tracker=new OrderWarningTracker(cancel);tracker.RegisterSource(101,0);return tracker;}
    private static void Reset(OrderWarningTracker tracker){tracker.Reset();tracker.RegisterSource(101,0);}
    private static OrderDeadline D(int order,double seconds){return new OrderDeadline(order,seconds);}
    private static OrderWarningCandidate? Observe(OrderWarningTracker t,double now,double seconds,bool running=true,bool allowed=true)
    {return t.Observe(101,0,new[]{D(1,seconds)},now,running,allowed);}
    private static void Crossing()
    {
        var t=Tracker(_=>{});
        Check(!Observe(t,0,6).HasValue);
        var warning=Observe(t,1000,5);Check(warning.HasValue);
        Check(warning.Value.Source==101 && warning.Value.Order==1 && warning.Value.Team==0 && t.IsCurrent(warning.Value.Entity));
        Check(!Observe(t,1100,4.9).HasValue && !Observe(t,3000,8).HasValue && !Observe(t,4000,4).HasValue);
    }
    private static void Baseline()
    {
        var cancelled=new List<int>();var t=Tracker(cancelled.Add);
        Check(!Observe(t,0,4).HasValue && !Observe(t,3000,3).HasValue);
        Reset(t);Check(!Observe(t,0,6).HasValue && !Observe(t,100,double.NaN).HasValue && !Observe(t,1000,4).HasValue);
        Reset(t);Check(!Observe(t,0,double.PositiveInfinity).HasValue && !Observe(t,1000,4).HasValue);
        Reset(t);Check(!Observe(t,0,6).HasValue && !Observe(t,100,double.NegativeInfinity).HasValue && !Observe(t,1000,4).HasValue);
        Reset(t);Check(!Observe(t,0,6).HasValue && !Observe(t,1000,0).HasValue);
    }
    private static void Suppression()
    {
        var t=Tracker(_=>{});
        Observe(t,0,6);Check(!Observe(t,1000,4.8,running:false).HasValue && !Observe(t,4000,4.8).HasValue);
        Reset(t);Observe(t,0,6);Check(!Observe(t,1000,4.8,allowed:false).HasValue && !Observe(t,4000,4.7).HasValue);
    }
    private static void Multiple()
    {
        var t=Tracker(_=>{});
        Check(!t.Observe(101,0,new[]{D(1,6),D(2,6)},0,true,true).HasValue);
        var urgent=t.Observe(101,0,new[]{D(1,4.8),D(2,4.6)},1000,true,true);
        Check(urgent.HasValue && urgent.Value.Order==2);
        Check(!t.Observe(101,0,new[]{D(1,4),D(2,4),D(3,6)},1500,true,true).HasValue);
        Check(!t.Observe(101,0,new[]{D(1,3.5),D(2,3.5),D(3,5)},2000,true,true).HasValue);
        Check(!t.Observe(101,0,new[]{D(3,4),D(4,6)},4000,true,true).HasValue);
        var next=t.Observe(101,0,new[]{D(3,3.5),D(4,5)},4100,true,true);
        Check(next.HasValue && next.Value.Order==4 && next.Value.Entity!=urgent.Value.Entity);
    }
    private static void Removal()
    {
        var cancelled=new List<int>();var t=Tracker(cancelled.Add);
        Observe(t,0,6);var first=Observe(t,1000,5).Value;
        t.Remove(101,1);Check(cancelled.Contains(first.Entity) && !t.IsCurrent(first.Entity));
        Check(!Observe(t,1200,4).HasValue);t.Remove(101,1);
        Observe(t,3000,6);var reused=Observe(t,4000,5).Value;Check(reused.Entity!=first.Entity);
        Observe(t,4100,0);Check(!t.IsCurrent(reused.Entity) && cancelled.Contains(reused.Entity));
        Reset(t);Observe(t,5000,6);var reset=Observe(t,6000,5).Value;Reset(t);Check(!t.IsCurrent(reset.Entity) && cancelled.Contains(reset.Entity));
        Observe(t,7000,6);var removed=Observe(t,8000,5).Value;
        t.Observe(101,0,new OrderDeadline[0],8100,true,true);Check(cancelled.Contains(removed.Entity) && !t.IsCurrent(removed.Entity));
    }
    private static void Replacement()
    {
        var cancelled=new List<int>();var t=Tracker(cancelled.Add);
        Observe(t,0,6);var first=Observe(t,1000,5).Value;
        t.RegisterSource(102,1);Check(!t.Observe(102,1,new[]{D(1,6)},2000,true,true).HasValue);
        var other=t.Observe(102,1,new[]{D(1,5)},3000,true,true).Value;Check(other.Entity!=first.Entity);
        t.RegisterSource(102,0);Check(!t.Observe(102,0,new[]{D(1,4)},4000,true,true).HasValue && !t.IsCurrent(other.Entity));
        Reset(t);Observe(t,0,6);t.Suspend();Check(!Observe(t,3000,4).HasValue);
        Reset(t);Observe(t,0,6);t.Suspend();Check(!Observe(t,1000,5.5).HasValue && Observe(t,2000,5).HasValue);
    }
    private sealed class Motors:IControllerRumbleBackend
    {
        internal float Left,Right;internal int Nonzero;
        public bool IsConnected(int index){return true;}
        public bool SetMotors(int index,float left,float right){Left=left;Right=right;if(left>0 || right>0)Nonzero++;return true;}
    }
    private sealed class Sound:IRewardAudioBackend
    {internal int Plays,Stops;internal bool Playing;public bool Play(int star,float volume){Plays++;Playing=true;return true;}public void Stop(){Stops++;Playing=false;}}
    private sealed class Rig
    {
        internal readonly Motors Motors=new Motors();internal readonly Sound Sound=new Sound();
        internal readonly HapticEngine Engine;internal readonly FeedbackCoordinator Coordinator;
        internal Rig(){Engine=new HapticEngine(Motors);Coordinator=new FeedbackCoordinator(Engine,new RewardOutput(Engine,Sound,audioDurationMs:_=>10000));}
        internal bool Emit(GameEventType type,double now,int entity=1,bool allowed=true,int team=0)
        {var e=Event(type,now,entity,team);return Coordinator.Emit(e,new ControllerBinding(0,0),type+":"+entity,EventFeedback.For(type).Pattern,now,.75f,1,allowed);}
    }
    private static GameEvent Event(GameEventType type,double now,int entity,int team=0)
    {return new GameEvent(type,EventScope.LocalTeam,now,0,0,entity,true,false,EventConfidence.ConfirmedState,"fixture",team,0);}
    private static void Wave()
    {
        var rig=new Rig();Check(rig.Emit(GameEventType.OrderWarning,0));rig.Engine.Tick(0);
        Check(rig.Motors.Left==0 && Math.Abs(rig.Motors.Right-.2625f)<.00001);
        rig.Engine.Tick(80);Check(rig.Motors.Right==0);rig.Engine.Tick(159);Check(rig.Motors.Right==0);
        rig.Engine.Tick(160);Check(Math.Abs(rig.Motors.Right-.2625f)<.00001);
        rig.Engine.Tick(240);Check(rig.Motors.Left==0 && rig.Motors.Right==0 && rig.Sound.Plays==0);
    }
    private static void Priority()
    {
        var rig=new Rig();Check(rig.Emit(GameEventType.StarMilestone4,0));int stops=rig.Sound.Stops;
        Check(!rig.Emit(GameEventType.OrderWarning,100));Check(rig.Sound.Playing && rig.Sound.Stops==stops);
        Check(rig.Emit(GameEventType.OrderWarning,1000,2));rig.Engine.Tick(1000);Check(rig.Sound.Playing && rig.Sound.Stops==stops);
        Check(rig.Emit(GameEventType.FireStart,1100));Check(!rig.Sound.Playing);
        stops=rig.Sound.Stops;Check(!rig.Emit(GameEventType.OrderWarning,1200,3) && rig.Sound.Stops==stops);
    }
    private static void Feature()
    {
        var rig=new Rig();Check(rig.Emit(GameEventType.StarMilestone4,0));Check(rig.Emit(GameEventType.OrderWarning,1000));rig.Engine.Tick(1000);
        rig.Coordinator.SetFeatureSwitches(true,true,false,1010);Check(rig.Motors.Right==0 && rig.Sound.Playing);
        Check(!rig.Emit(GameEventType.OrderWarning,3100,2));
        Check(rig.Coordinator.Preview(GameEventType.OrderWarning,0,"manual-warning",EventFeedback.For(GameEventType.OrderWarning).Pattern,3200,.75f,1,null));
        rig.Engine.Tick(3200);Check(rig.Motors.Right>0 && rig.Sound.Playing);
    }
    private static void QueueAndRouting()
    {
        var rig=new Rig();var t=Tracker(entity=>rig.Coordinator.Cancel(GameEventType.OrderWarning,entity,1100));
        Observe(t,0,6);var warning=Observe(t,1000,5).Value;var queue=new FeedbackQueue();
        queue.Enqueue(Event(GameEventType.OrderWarning,1000,warning.Entity),null);t.Remove(101,1);
        queue.Drain((e,key)=>rig.Coordinator.Emit(e,new ControllerBinding(0,0),"queued",EventFeedback.For(e.EventType).Pattern,1100,.75f,1,t.IsCurrent(e.EntityIdentity)));
        rig.Engine.Tick(1100);Check(rig.Motors.Nonzero==0);
        Check(!rig.Emit(GameEventType.OrderWarning,2000,team:1));
        Check(!rig.Emit(GameEventType.OrderWarning,2000,team:-1));
        Check(PersonalFeedbackPolicy.AllowsAutomatic(Event(GameEventType.OrderWarning,2000,1)));
    }
    private static void SuspendedQueue()
    {
        var t=Tracker(_=>{});Observe(t,0,6);var warning=Observe(t,1000,5).Value;
        t.Suspend();Check(!Observe(t,1200,4.8).HasValue && !t.IsCurrent(warning.Entity));
    }
    private static void RecoveryBaseline()
    {
        var t=Tracker(_=>{});Observe(t,0,6);Observe(t,500,5.1,running:false);
        Check(!Observe(t,1000,4.9).HasValue);
        Reset(t);Observe(t,0,6);Observe(t,500,5.1,allowed:false);
        Check(!Observe(t,1000,4.9).HasValue);
        Reset(t);Observe(t,0,6);Observe(t,500,6,allowed:false);
        Check(!Observe(t,1000,5.5).HasValue && Observe(t,1500,4.9).HasValue);
    }
    private static void SuppressedReceipt()
    {
        foreach(bool running in new[]{false,true})
        {
            var cancelled=new List<int>();var t=Tracker(cancelled.Add);
            Observe(t,0,6);var warning=Observe(t,1000,5).Value;
            Observe(t,1050,4.99,running:running,allowed:!running);
            Check(!t.IsCurrent(warning.Entity) && cancelled.Contains(warning.Entity));
            Observe(t,1100,4.9);Check(!t.IsCurrent(warning.Entity));
        }
    }
    private static void LiveReplacement()
    {
        var cancelled=new List<int>();var t=Tracker(cancelled.Add);t.RegisterSource(201,1);
        Observe(t,0,6);t.Observe(201,1,new[]{D(1,6)},0,true,true);
        var old=Observe(t,1000,5).Value;
        Check(t.RegisterSource(102,0) && !t.IsCurrent(old.Entity) && cancelled.Contains(old.Entity));
        Check(!Observe(t,2000,6).HasValue && !Observe(t,3000,4).HasValue);
        var other=t.Observe(201,1,new[]{D(1,5)},3100,true,true);Check(other.HasValue && other.Value.Team==1);
        Check(!t.Observe(102,0,new[]{D(1,6)},4000,true,true).HasValue);
        Check(t.Observe(102,0,new[]{D(1,5)},6000,true,true).HasValue);
    }
    private static void InvalidRegistration()
    {
        foreach(int unknown in new[]{2,-1})
        {
            var cancelled=new List<int>();var t=Tracker(cancelled.Add);Observe(t,0,6);var old=Observe(t,1000,5).Value;
            Check(!t.RegisterSource(101,unknown) && !t.IsCurrent(old.Entity) && cancelled.Contains(old.Entity));
            Check(!Observe(t,2000,6).HasValue && !Observe(t,3000,4).HasValue);
            t.RegisterSource(101,0);Check(!Observe(t,4000,6).HasValue && Observe(t,5000,5).HasValue);
        }
    }
}
