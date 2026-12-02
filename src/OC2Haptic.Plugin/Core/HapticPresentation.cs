using System;
namespace OC2Haptic.Core
{
    public enum HapticPreset { Standard, Light, RemindersOnly }
    public static class HapticPresentation
    {
        public static HapticSide SideOf(float screenOffset)
        {return float.IsNaN(screenOffset)||float.IsInfinity(screenOffset)?HapticSide.Center:
            screenOffset<-.08f?HapticSide.Left:screenOffset>.08f?HapticSide.Right:HapticSide.Center;}
        public static HapticPattern Apply(GameEventType type,HapticPattern pattern,HapticPreset preset,HapticSide side)
        {
            if(pattern==null || type==GameEventType.TestPulse)return pattern;
            bool alert=type==GameEventType.DeliveryFailure || type==GameEventType.OrderExpired ||
                GameEventTypes.UsesWarningSwitch(type) || type==GameEventType.RoundCountdown;
            if(preset==HapticPreset.RemindersOnly && !alert)return null;
            bool action=type==GameEventType.ThrowSuccess || type==GameEventType.CatchSuccess || type==GameEventType.DeliverySuccess ||
                (type>=GameEventType.DeliveryOrdered && type<=GameEventType.ComboLevel4);
            bool light=preset==HapticPreset.Light && (action || GameEventTypes.IsStar(type));
            bool directional=(type==GameEventType.FireStart || type==GameEventType.BurnWarning) && side!=HapticSide.Center;
            if(!light && !directional)return pattern;
            var segments=new HapticSegment[pattern.Count];
            for(int i=0;i<segments.Length;i++)
            {
                var s=pattern.SegmentAt(i);float left=s.Left,right=s.Right;
                if(light){left*=.7f;right*=.7f;}
                if(directional && (left>0 || right>0))
                {
                    float low=side==HapticSide.Left?1.2f:.8f,high=side==HapticSide.Left?.8f:1.2f;
                    left=Math.Min(1,left*low);
                    right=right==0?Math.Min(.12f,.1f*high):Math.Min(1,right*high);
                }
                int duration=light && action?Math.Max(1,(int)Math.Round(s.DurationMs*.75,MidpointRounding.AwayFromZero)):s.DurationMs;
                segments[i]=new HapticSegment(left,right,duration);
            }
            return pattern.MaxDurationMs==950?HapticPattern.Extended(segments):
                pattern.MaxDurationMs==850?HapticPattern.Celebration(segments):new HapticPattern(segments);
        }
    }
}
