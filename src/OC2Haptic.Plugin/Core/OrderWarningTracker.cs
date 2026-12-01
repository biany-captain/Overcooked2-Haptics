using System;
using System.Collections.Generic;

namespace OC2Haptic.Core
{
    public struct OrderDeadline
    {
        public readonly int Order;
        public readonly double Seconds;
        public OrderDeadline(int order,double seconds){Order=order;Seconds=seconds;}
    }
    public struct OrderWarningCandidate
    {
        public readonly int Source,Team,Order,Entity;
        public readonly double Remaining;
        internal OrderWarningCandidate(int source,int team,int order,int entity,double remaining)
        {Source=source;Team=team;Order=order;Entity=entity;Remaining=remaining;}
    }
    // Consumes the HUD's clock; never advances an independent order timer.
    public sealed class OrderWarningTracker
    {
        private readonly Action<int> cancel;
        private readonly Dictionary<int,Source> sources=new Dictionary<int,Source>();
        private readonly Dictionary<int,Order> entities=new Dictionary<int,Order>();
        private readonly List<int> removed=new List<int>();
        private int sequence;
        private double nextNotice;
        public OrderWarningTracker(Action<int> cancel){this.cancel=cancel;}
        public OrderWarningCandidate? Observe(int source,int team,IList<OrderDeadline> orders,double now,bool running,bool allowed)
        {
            if(source==0 || team<0 || team>1 || !Finite(now) || now<0)return null;
            Source state;
            if(sources.TryGetValue(source,out state) && state.Team!=team){RemoveSource(source);state=null;}
            if(state==null){state=new Source{Team=team};sources.Add(source,state);}
            foreach(var order in state.Orders.Values)order.Seen=false;
            OrderWarningCandidate? selected=null;
            foreach(var reading in orders)
            {
                Order order;
                if(!state.Orders.TryGetValue(reading.Order,out order))
                {
                    order=new Order{Entity=++sequence};state.Orders.Add(reading.Order,order);entities.Add(order.Entity,order);
                }
                order.Seen=true;
                double seconds=reading.Seconds;
                if(!Finite(seconds) || seconds<0)
                {cancel(order.Entity);order.Previous=null;order.Remaining=double.NaN;continue;}
                bool crossing=order.Previous.HasValue && order.Previous.Value>5 && seconds>0 && seconds<=5 && !order.Consumed;
                order.Previous=seconds;order.Remaining=seconds;
                if(seconds<=5)order.Consumed=true; // Disabled/suppressed crossings are consumed too.
                if(seconds<=0)cancel(order.Entity);
                if(crossing && running && allowed && now>=nextNotice &&
                    (!selected.HasValue || seconds<selected.Value.Remaining))
                    selected=new OrderWarningCandidate(source,team,reading.Order,order.Entity,seconds);
            }
            removed.Clear();foreach(var pair in state.Orders)if(!pair.Value.Seen)removed.Add(pair.Key);
            foreach(int id in removed)Remove(source,id);
            if(selected.HasValue)nextNotice=now+2000;
            return selected;
        }
        public void Remove(int source,int order)
        {
            Source state;Order entry;
            if(!sources.TryGetValue(source,out state) || !state.Orders.TryGetValue(order,out entry))return;
            cancel(entry.Entity);entities.Remove(entry.Entity);state.Orders.Remove(order);
        }
        public bool IsCurrent(int entity)
        {Order order;return entities.TryGetValue(entity,out order) && order.Remaining>0 && order.Remaining<=5;}
        public void Suspend()
        {
            foreach(var source in sources.Values)foreach(var entry in source.Orders.Values)
            {
                cancel(entry.Entity);entities.Remove(entry.Entity);
                entry.Entity=++sequence;entry.Previous=null;entry.Remaining=double.NaN;
                entities.Add(entry.Entity,entry);
            }
        }
        public void Reset()
        {foreach(var entry in entities.Values)cancel(entry.Entity);sources.Clear();entities.Clear();removed.Clear();nextNotice=0;}
        public void RemoveSource(int source)
        {
            Source state;if(!sources.TryGetValue(source,out state))return;
            foreach(var order in state.Orders.Values){cancel(order.Entity);entities.Remove(order.Entity);}
            sources.Remove(source);
        }
        private static bool Finite(double value){return !double.IsNaN(value) && !double.IsInfinity(value);}
        private sealed class Source
        {internal int Team;internal readonly Dictionary<int,Order> Orders=new Dictionary<int,Order>();}
        private sealed class Order
        {internal int Entity;internal bool Seen,Consumed;internal double? Previous;internal double Remaining;}
    }
}
