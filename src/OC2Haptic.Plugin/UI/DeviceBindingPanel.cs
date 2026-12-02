using System;
using System.Collections.Generic;
using System.Diagnostics;
using OC2Haptic.Config;
using OC2Haptic.Core;
using OC2Haptic.GameEvents;
using UnityEngine;

namespace OC2Haptic.UI
{
    internal sealed class DeviceBindingPanel
    {
        private readonly HapticConfig settings;
        private readonly Func<int,bool> connected,preview;
        private readonly Func<ControllerBinding,string> apply;
        private readonly Action stop;
        private readonly Action<string> log;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private MenuBindingDraft draft;
        private BindingPadChoice[] pads=new BindingPadChoice[0];
        private readonly List<int> outputs=new List<int>();
        private bool expanded,padDropdown,outputDropdown;
        private double nextRefresh;
        private GUIStyle selectorStyle;
        private string status="未保存的选择不会改变当前绑定。";
        internal DeviceBindingPanel(HapticConfig settings,Func<int,bool> connected,Func<int,bool> preview,
            Func<ControllerBinding,string> apply,Action stop,Action<string> log)
        {this.settings=settings;this.connected=connected;this.preview=preview;this.apply=apply;this.stop=stop;this.log=log;ResetDraft();}
        internal int Rows {get{return expanded?6+(padDropdown?pads.Length+1:0)+(outputDropdown?outputs.Count+1:0):1;}}
        private void ResetDraft(){draft=new MenuBindingDraft(new ControllerBinding(settings.LocalPadSlot.Value,settings.XInputIndex.Value));}
        internal void Close()
        {expanded=false;padDropdown=false;outputDropdown=false;ResetDraft();status="未保存的选择不会改变当前绑定。";}
        internal void InvalidatePreview(){draft.InvalidatePreview();}
        internal void Update(){if(expanded)Refresh(false);}
        private void Refresh(bool force)
        {
            double now=clock.Elapsed.TotalMilliseconds;if(!force && now<nextRefresh)return;nextRefresh=now+250;
            pads=LocalBindingCandidates.Read();outputs.Clear();for(int i=0;i<4;i++)if(connected(i))outputs.Add(i);
            draft.Refresh(pads,outputs);
        }
        private string PadText()
        {
            if(draft.Selected.LocalPad==-1)return "本地厨师：未绑定";
            foreach(var pad in pads)if(pad.Pad==draft.Selected.LocalPad)return pad.Caption;
            return "游戏 Pad "+draft.Selected.LocalPad+"（当前未检测到）";
        }
        private string OutputText()
        {return draft.Selected.XInputIndex==-1?"手柄输出：未绑定":"手柄输出：XInput "+draft.Selected.XInputIndex+(outputs.Contains(draft.Selected.XInputIndex)?"（已连接）":"（已断开）");}
        private string Note {get{return pads.Length==0?"尚未检测到本地厨师，请进入关卡后选择。可先试震所选手柄；不要按编号猜映射。":"选择本地厨师和手柄，试震后确认并保存。变更选择、连接或设置后需重新试震。";}}
        private bool Changed {get{return draft.Selected.LocalPad!=settings.LocalPadSlot.Value || draft.Selected.XInputIndex!=settings.XInputIndex.Value;}}
        private void Styles(GUIStyle button){if(selectorStyle==null)selectorStyle=new GUIStyle(button){wordWrap=true};}
        internal float RowHeight(float width,GUIStyle button,GUIStyle note)
        {
            Styles(button);float height=Height(selectorStyle,"设备绑定  ▼",width-8);
            if(!expanded)return height;
            height=Mathf.Max(height,Height(note,Note,width-8),Height(note,status,width-8),Height(selectorStyle,PadText()+"  ▼",width-8),Height(selectorStyle,OutputText()+"  ▼",width-8));
            foreach(var pad in pads)height=Mathf.Max(height,Height(selectorStyle,"● "+pad.Caption,width-28));
            return Mathf.Max(height,Height(selectorStyle,"试震所选手柄 · 80ms",(width-16)/2),Height(selectorStyle,"确认手柄并保存",(width-16)/2));
        }
        private static float Height(GUIStyle style,string text,float width){return Mathf.Ceil(style.CalcHeight(new GUIContent(text),width))+8;}
        internal void Draw(float width,float row,GUIStyle button,GUIStyle note,bool enabled)
        {
            Styles(button);float y=0;
            // Keep this GUI pass on the measured row set; button changes render next pass.
            bool showExpanded=expanded,showPads=padDropdown,showOutputs=outputDropdown;
            if(GUI.Button(new Rect(4,y,width-8,row-8),"设备绑定"+(expanded?"  ▲":"  ▼"),selectorStyle))
            {
                stop();if(expanded)Close();else{expanded=true;ResetDraft();Refresh(true);}
            }
            if(!showExpanded)return;y+=row;
            GUI.Label(new Rect(4,y,width-8,row-8),Note,note);y+=row;
            if(GUI.Button(new Rect(4,y,width-8,row-8),PadText()+(padDropdown?"  ▲":"  ▼"),selectorStyle))
            {padDropdown=!padDropdown;outputDropdown=false;}
            y+=row;
            if(showPads)
            {
                if(GUI.Button(new Rect(14,y,width-28,row-8),"未绑定",selectorStyle)){stop();draft.SelectPad(-1);padDropdown=false;}y+=row;
                foreach(var pad in pads)
                {
                    if(GUI.Button(new Rect(14,y,width-28,row-8),(draft.Selected.LocalPad==pad.Pad?"● ":"  ")+pad.Caption,selectorStyle))
                    {stop();draft.SelectPad(pad.Pad);padDropdown=false;}
                    y+=row;
                }
            }
            if(GUI.Button(new Rect(4,y,width-8,row-8),OutputText()+(outputDropdown?"  ▲":"  ▼"),selectorStyle))
            {outputDropdown=!outputDropdown;padDropdown=false;}
            y+=row;
            if(showOutputs)
            {
                if(GUI.Button(new Rect(14,y,width-28,row-8),"未绑定",selectorStyle)){stop();draft.SelectOutput(-1);outputDropdown=false;}y+=row;
                foreach(int output in outputs)
                {
                    if(GUI.Button(new Rect(14,y,width-28,row-8),(draft.Selected.XInputIndex==output?"● ":"  ")+"XInput "+output,selectorStyle))
                    {stop();draft.SelectOutput(output);outputDropdown=false;}
                    y+=row;
                }
            }
            float half=(width-16)/2;
            GUI.enabled=enabled && settings.HapticsEnabled.Value && settings.Intensity>0 && draft.CanPreview;
            if(GUI.Button(new Rect(4,y,half,row-8),"试震所选手柄 · 80ms",selectorStyle))
            {
                stop();Refresh(true);var attempted=draft.BeginPreview();bool accepted=preview(attempted.Binding.XInputIndex);
                Refresh(true);draft.RecordPreview(attempted,accepted);
                status=!accepted?"未播放：检查震动总控、强度和连接，再试一次。":!Changed?"试震已安排；当前就是此绑定，无需重复保存。":draft.CanSave?
                    "试震已安排。确认是手里这只后，点击「确认手柄并保存」。":"试震已安排；选择有效本地Pad后，请重新试震再保存。";
                log("Binding preview | XInput="+attempted.Binding.XInputIndex+" accepted="+accepted+"; physical confirmation is user-owned.");
            }
            GUI.enabled=enabled && Changed && draft.CanSave;
            if(GUI.Button(new Rect(12+half,y,half,row-8),draft.IsUnbound?"保存未绑定":"确认手柄并保存",selectorStyle))
            {
                Refresh(true);
                if(!draft.CanSave)status="目标已变化，请重新选择并试震。";
                else
                {
                    var selected=draft.Selected;string error=apply(selected);
                    if(error==null){ResetDraft();Refresh(true);status="已保存：游戏 Pad "+settings.LocalPadSlot.Value+" → XInput "+settings.XInputIndex.Value+"。关闭菜单后恢复操作。";}
                    else status=error;
                }
            }
            GUI.enabled=enabled;y+=row;
            GUI.Label(new Rect(4,y,width-8,row-8),status,note);
        }
    }
}
