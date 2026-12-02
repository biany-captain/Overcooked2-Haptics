using System;
using System.Collections.Generic;
using OC2Haptic.Core;

internal static class MenuBindingTests
{
    internal static void Add(Dictionary<string,Action> tests)
    {
        tests.Add("binding catalog excludes remote keyboard unknown and cross-team ambiguity", Catalog);
        tests.Add("binding draft never guesses or changes a saved unavailable selection", NoGuess);
        tests.Add("binding save needs matching successful preview and changing choice retires it", Preview);
        tests.Add("binding hotplug and actor replacement retire preview without replay", ChangedSources);
        tests.Add("binding unbound commit needs no output and partial pair cannot save", Unbound);
        tests.Add("binding preview invalidation keeps selection but revokes save", Invalidation);
        tests.Add("binding late preview cannot confirm a replaced source under the same pad", LatePreview);
    }
    private static void Check(bool value){if(!value)throw new Exception("Binding contract failed");}
    private static PersonalActor Actor(int chef,int player,int pad,int team=0,bool local=true,bool keyboard=false)
    {return new PersonalActor(chef,player,pad,team,local,keyboard);}
    private static BindingPadChoice P(int pad,string identity="chef1"){return new BindingPadChoice(pad,"local",identity);}
    private static void Catalog()
    {
        var choices=BindingPadCatalog.FromActors(new[]{Actor(2,1,2),Actor(1,0,0),Actor(1,0,0),Actor(3,2,0),
            Actor(4,3,3,local:false),Actor(5,4,4,keyboard:true),Actor(6,5,5,team:2),Actor(0,0,6),
            Actor(7,6,7),Actor(8,7,7,team:1)});
        Check(choices.Length==2 && choices[0].Pad==0 && choices[1].Pad==2);
        Check(choices[0].Caption.Contains("2") && !string.IsNullOrEmpty(choices[0].Identity));
        var reordered=BindingPadCatalog.FromActors(new[]{Actor(3,2,0),Actor(1,0,0)});
        Check(reordered[0].Identity==choices[0].Identity);
        var replaced=BindingPadCatalog.FromActors(new[]{Actor(9,0,0),Actor(3,2,0)});
        Check(replaced[0].Identity!=choices[0].Identity);
    }
    private static void NoGuess()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(-1,-1));
        draft.Refresh(new[]{P(0)},new[]{0});Check(draft.Selected.LocalPad==-1 && draft.Selected.XInputIndex==-1);
        draft=new MenuBindingDraft(new ControllerBinding(2,3));draft.Refresh(new[]{P(0)},new[]{0});
        Check(draft.Selected.LocalPad==2 && draft.Selected.XInputIndex==3 && !draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),true);Check(!draft.CanSave);
    }
    private static void Preview()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(-1,-1));draft.Refresh(new[]{P(0),P(1)},new[]{0,1});
        draft.SelectPad(0);draft.SelectOutput(0);Check(!draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),false);Check(!draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),true);Check(draft.CanSave);
        var attempted=draft.BeginPreview();draft.SelectOutput(1);Check(!draft.CanSave);
        draft.RecordPreview(attempted,true);Check(!draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),true);Check(draft.CanSave);
        draft.SelectPad(1);Check(!draft.CanSave);
    }
    private static void ChangedSources()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(0,0));draft.Refresh(new[]{P(0)},new[]{0});
        draft.RecordPreview(draft.BeginPreview(),true);Check(draft.CanSave);
        draft.Refresh(new[]{P(0),P(1)},new[]{0,1});Check(draft.CanSave);
        draft.Refresh(new[]{P(0)},new int[0]);Check(!draft.CanSave);
        draft.Refresh(new[]{P(0)},new[]{0});Check(!draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),true);draft.Refresh(new[]{P(0,"newchef")},new[]{0});Check(!draft.CanSave);
        draft.RecordPreview(draft.BeginPreview(),true);draft.Refresh(new BindingPadChoice[0],new[]{0});Check(!draft.CanSave);
        draft.Refresh(new[]{P(0,"newchef")},new[]{0});Check(!draft.CanSave);
    }
    private static void Unbound()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(0,0));draft.Refresh(new[]{P(0)},new[]{0});
        draft.SelectOutput(-1);Check(draft.Selected.LocalPad==-1 && draft.Selected.XInputIndex==-1 && draft.CanSave);
        draft.SelectPad(0);Check(!draft.CanSave);
        draft.SelectPad(-1);draft.SelectOutput(0);Check(!draft.CanSave);
        draft.SelectOutput(-1);Check(draft.CanSave);
    }
    private static void Invalidation()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(0,0));draft.Refresh(new[]{P(0)},new[]{0});
        draft.RecordPreview(draft.BeginPreview(),true);draft.InvalidatePreview();
        Check(!draft.CanSave && draft.Selected.LocalPad==0 && draft.Selected.XInputIndex==0);
    }
    private static void LatePreview()
    {
        var draft=new MenuBindingDraft(new ControllerBinding(0,0));draft.Refresh(new[]{P(0)},new[]{0});
        var attempt=draft.BeginPreview();draft.Refresh(new[]{P(0,"replacement")},new[]{0});
        draft.RecordPreview(attempt,true);Check(!draft.CanSave);
    }
}
