using System;
using System.Collections.Generic;
namespace OC2Haptic.Core
{
    public sealed class RoundCueTracker
    {
        private static readonly int[] Thresholds={10,5,3,2,1};
        private readonly HashSet<int> fired=new HashSet<int>();
        private int source;
        private double previous;
        private bool baseline,armed,finished;
        public int? Observe(int owner,double remaining,bool allowed)
        {
            if(owner!=source){Reset();source=owner;}
            if(owner==0 || !allowed || !Finite(remaining) || remaining<0){Suspend();return null;}
            if(finished)return null;
            if(!baseline){previous=remaining;baseline=true;armed=remaining>0;return null;}
            int? selected=null;
            foreach(int threshold in Thresholds)
                if(previous>threshold && remaining<=threshold && fired.Add(threshold) && remaining>0)selected=threshold;
            previous=remaining;return selected;
        }
        public bool Complete(int owner,double preFinaliseRemaining,int stars,bool nativeFinished,bool allowed,bool sameFrameStar=false)
        {
            if(owner==0 || owner!=source || finished)return false;
            finished=true;
            return armed && nativeFinished && allowed && Finite(preFinaliseRemaining) && preFinaliseRemaining==0 && stars>=1 && !sameFrameStar;
        }
        private static bool Finite(double value){return !double.IsNaN(value) && !double.IsInfinity(value);}
        public void Suspend(){baseline=false;armed=false;}
        public void Reset(){source=0;previous=0;baseline=armed=finished=false;fired.Clear();}
    }
}
