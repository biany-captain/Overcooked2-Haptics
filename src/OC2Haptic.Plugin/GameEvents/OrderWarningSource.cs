using System;
using System.Collections.Generic;
using OC2Haptic.Core;

namespace OC2Haptic.GameEvents
{
    // Only registered native order GUIs are read. No scene lookup or private timer.
    internal sealed class OrderWarningSource
    {
        private readonly OrderWarningTracker tracker;
        private readonly Func<int,bool> allowTeam;
        private readonly Dictionary<int,Binding> sources=new Dictionary<int,Binding>();
        private readonly List<int> dead=new List<int>();
        internal OrderWarningSource(Action<int> cancel,Func<int,bool> allowTeam)
        {tracker=new OrderWarningTracker(cancel);this.allowTeam=allowTeam;}
        internal void Register(RecipeFlowGUI gui,ClientOrderControllerBase controller,int team)
        {
            if(gui==null)return;
            int source=gui.GetInstanceID();bool valid=controller!=null && team>=0 && team<=1;
            dead.Clear();foreach(var entry in sources)
                if(entry.Value.Gui==null || entry.Key==source || (valid && entry.Value.Team==team))dead.Add(entry.Key);
            foreach(int id in dead){tracker.RemoveSource(id);sources.Remove(id);}
            if(!tracker.RegisterSource(source,valid?team:-1))return;
            sources[source]=new Binding{Gui=gui,Controller=controller,Team=team};
        }
        internal OrderWarningCandidate? Observe(RecipeFlowGUI gui,IList<RecipeFlowGUI.RecipeWidgetData> widgets,float delta,double now)
        {
            Binding binding;if(gui==null || !sources.TryGetValue(gui.GetInstanceID(),out binding) ||
                !object.ReferenceEquals(gui,binding.Gui) || now<binding.NextSample)return null;
            binding.NextSample=now+200;
            binding.Orders.Clear();
            foreach(var data in widgets)
            {
                if(data==null)continue;
                double remaining=double.NaN;
                if(data.m_widget!=null && Finite(data.m_timeLimit) && data.m_timeLimit>0)
                {
                    float fraction=data.m_widget.GetTimePropRemaining();
                    if(Finite(fraction) && fraction>=0 && fraction<=1)remaining=(double)fraction*data.m_timeLimit;
                }
                binding.Orders.Add(new OrderDeadline(data.m_order,remaining));
            }
            bool running=Finite(delta) && delta>0 && binding.Controller.EnableOrderExpiration && gui.isActiveAndEnabled;
            return tracker.Observe(gui.GetInstanceID(),binding.Team,binding.Orders,now,running,allowTeam(binding.Team));
        }
        internal void Remove(RecipeFlowGUI gui,int order)
        {if(gui!=null)tracker.Remove(gui.GetInstanceID(),order);}
        internal bool IsCurrent(int entity){return tracker.IsCurrent(entity);}
        internal void Suspend(){tracker.Suspend();foreach(var binding in sources.Values)binding.NextSample=0;}
        internal void Reset()
        {
            tracker.Reset();foreach(var pair in sources)
            {pair.Value.NextSample=0;if(pair.Value.Gui!=null)tracker.RegisterSource(pair.Key,pair.Value.Team);}
        }
        internal void Clear(){tracker.Reset();sources.Clear();}
        private static bool Finite(float value){return !float.IsNaN(value) && !float.IsInfinity(value);}
        private sealed class Binding
        {
            internal RecipeFlowGUI Gui;internal ClientOrderControllerBase Controller;internal int Team;internal double NextSample;
            internal readonly List<OrderDeadline> Orders=new List<OrderDeadline>();
        }
    }
}
