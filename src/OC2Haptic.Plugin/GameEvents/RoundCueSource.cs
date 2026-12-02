using System;
using System.Reflection;
using HarmonyLib;
using OC2Haptic.Core;
namespace OC2Haptic.GameEvents
{
    internal sealed class RoundCueSource
    {
        private static readonly FieldInfo TimeLimit=AccessTools.Field(typeof(ClientRoundTimer),"m_timeLimit");
        private static readonly FieldInfo Finished=AccessTools.Field(typeof(ClientFlowControllerBase),"m_isFinished");
        private static readonly MethodInfo StarRating=AccessTools.Method(typeof(ClientCampaignFlowController),"GetStarRating",new[]{typeof(int)});
        private readonly RoundCueTracker tracker=new RoundCueTracker();
        private ClientCampaignFlowController owner;
        private GameEvent completion;
        private int lastStarFrame=-1,lastUrgentFrame=-1,completionFrame;
        internal string LastOutro {get;private set;}
        internal static double Remaining(IClientRoundTimer timer)
        {
            if(timer==null)return double.NaN;
            if(timer.GetType()==typeof(ClientModifiableRoundTimer))return Math.Max(0,timer.TimeElapsed);
            if(timer.GetType()!=typeof(ClientRoundTimer))return double.NaN;
            float limit=(float)TimeLimit.GetValue(timer);
            return limit>0?Math.Max(0,limit-timer.TimeElapsed):double.NaN;
        }
        internal GameEvent Observe(ClientCampaignFlowController flow,int pad,double now,bool allowed)
        {
            if(owner!=flow){Reset();owner=flow;}
            var timer=flow.RoundTimer;
            int? threshold=tracker.Observe(flow.GetInstanceID(),Remaining(timer),allowed && flow.InRound && timer!=null && !timer.IsSuppressed);
            return threshold.HasValue?PlayerResolver.FromHazard(GameEventType.RoundCountdown,threshold.Value,pad,now,"RoundCue:native-clock",true):null;
        }
        internal void NoteEvent(GameEvent e,int frame)
        {
            if(GameEventTypes.IsStar(e.EventType)){lastStarFrame=frame;completion=null;}
            var category=EventFeedback.For(e.EventType).Category;
            if(GameEventTypes.UsesWarningSwitch(e.EventType) || category==FeedbackCategory.Negative || category==FeedbackCategory.Emergency)
            {lastUrgentFrame=frame;completion=null;}
        }
        internal void BeforeOutro(ClientCampaignFlowController flow,int pad,double now,int frame,bool allowed)
        {
            if(owner!=flow){LastOutro="Round cue outro | source=unobserved candidate=false";return;}
            var target=PlayerResolver.FromHazard(GameEventType.RoundCompleted,flow.GetInstanceID(),pad,now,"RoundCue:pre-finalise-outro",true);
            int stars=0;
            if(target!=null && target.LocalTeamIdentity.HasValue)
            {var monitor=flow.GetMonitorForTeam((TeamID)target.LocalTeamIdentity.Value);if(monitor!=null && monitor.Score!=null)
                stars=(int)StarRating.Invoke(flow,new object[]{monitor.Score.GetTotalScore()});}
            double remaining=Remaining(flow.RoundTimer);bool finished=(bool)Finished.GetValue(flow);
            bool selected=tracker.Complete(flow.GetInstanceID(),remaining,stars,finished,allowed && lastUrgentFrame!=frame,lastStarFrame==frame);
            LastOutro="Round cue outro | preFinaliseRemaining="+remaining.ToString(System.Globalization.CultureInfo.InvariantCulture)+
                " stars="+stars+" nativeFinished="+finished+" allowed="+allowed+" sameFrameStar="+(lastStarFrame==frame)+" candidate="+selected;
            if(selected){completion=target;completionFrame=frame;}
        }
        internal GameEvent TakeCompletion(double now,int frame,bool inRound)
        {
            if(completion==null)return null;
            if(now<completion.TimestampMs || now-completion.TimestampMs>150 || owner==null || frame-completionFrame>2)
            {completion=null;return null;}
            if(inRound)return null;
            var result=completion;completion=null;return result;
        }
        internal void Suspend(){tracker.Suspend();completion=null;}
        internal void Reset(){tracker.Reset();owner=null;completion=null;lastStarFrame=lastUrgentFrame=-1;}
    }
}
