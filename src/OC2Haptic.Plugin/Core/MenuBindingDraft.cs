using System;
using System.Collections.Generic;
using System.Globalization;

namespace OC2Haptic.Core
{
    public struct BindingPreviewStamp
    {
        public readonly ControllerBinding Binding;
        internal readonly int Revision;
        internal BindingPreviewStamp(ControllerBinding binding,int revision){Binding=binding;Revision=revision;}
    }
    public sealed class BindingPadChoice
    {
        public readonly int Pad;
        public readonly string Caption,Identity;
        public BindingPadChoice(int pad,string caption,string identity){Pad=pad;Caption=caption;Identity=identity;}
    }
    public static class BindingPadCatalog
    {
        public static BindingPadChoice[] FromActors(IEnumerable<PersonalActor> actors)
        {
            var groups=new Dictionary<int,List<PersonalActor>>();
            foreach(var actor in actors)
            {
                if(actor==null || !actor.Eligible)continue;
                List<PersonalActor> group;if(!groups.TryGetValue(actor.Pad,out group))groups.Add(actor.Pad,group=new List<PersonalActor>());
                group.Add(actor);
            }
            var result=new List<BindingPadChoice>();
            foreach(var pair in groups)
            {
                int team=pair.Value[0].Team;bool ambiguous=false;var keys=new List<string>();
                foreach(var actor in pair.Value)
                {
                    if(actor.Team!=team){ambiguous=true;break;}
                    string key=actor.Chef.ToString(CultureInfo.InvariantCulture)+":"+actor.Player.ToString(CultureInfo.InvariantCulture)+":"+actor.Team;
                    if(!keys.Contains(key))keys.Add(key);
                }
                if(ambiguous)continue;
                keys.Sort(StringComparer.Ordinal);
                result.Add(new BindingPadChoice(pair.Key,"游戏 Pad "+pair.Key+" · 本地厨师 "+keys.Count+" 位",string.Join("|",keys.ToArray())));
            }
            result.Sort((a,b)=>a.Pad.CompareTo(b.Pad));return result.ToArray();
        }
    }
    public sealed class MenuBindingDraft
    {
        private readonly Dictionary<int,string> pads=new Dictionary<int,string>();
        private readonly HashSet<int> outputs=new HashSet<int>();
        private ControllerBinding selected;
        private bool previewed;
        private int revision;
        public MenuBindingDraft(ControllerBinding current){selected=current;}
        public ControllerBinding Selected {get{return selected;}}
        public bool IsUnbound {get{return selected.LocalPad==-1 && selected.XInputIndex==-1;}}
        public bool CanPreview {get{return outputs.Contains(selected.XInputIndex);}}
        public bool CanSave {get{return IsUnbound || (previewed && CanPreview && pads.ContainsKey(selected.LocalPad));}}
        public void Refresh(IEnumerable<BindingPadChoice> choices,IEnumerable<int> connected)
        {
            string before,after;pads.TryGetValue(selected.LocalPad,out before);
            bool wasConnected=outputs.Contains(selected.XInputIndex);
            pads.Clear();foreach(var choice in choices)if(choice.Pad>=0 && choice.Pad<15 && !string.IsNullOrEmpty(choice.Identity))pads[choice.Pad]=choice.Identity;
            outputs.Clear();foreach(int index in connected)if(index>=0 && index<4)outputs.Add(index);
            pads.TryGetValue(selected.LocalPad,out after);
            if(before!=after || wasConnected!=outputs.Contains(selected.XInputIndex))InvalidatePreview();
        }
        public void SelectPad(int pad)
        {Select(pad==-1?new ControllerBinding(-1,-1):new ControllerBinding(pad,selected.XInputIndex));}
        public void SelectOutput(int index)
        {Select(index==-1?new ControllerBinding(-1,-1):new ControllerBinding(selected.LocalPad,index));}
        private void Select(ControllerBinding value)
        {
            if(value.LocalPad==selected.LocalPad && value.XInputIndex==selected.XInputIndex)return;
            selected=value;InvalidatePreview();
        }
        public BindingPreviewStamp BeginPreview(){return new BindingPreviewStamp(selected,revision);}
        public void RecordPreview(BindingPreviewStamp attempted,bool accepted)
        {previewed=accepted && attempted.Revision==revision && CanPreview && pads.ContainsKey(selected.LocalPad) && attempted.Binding.LocalPad==selected.LocalPad && attempted.Binding.XInputIndex==selected.XInputIndex;}
        public void InvalidatePreview(){previewed=false;revision++;}
    }
}
