using System;
using BepInEx.Logging;
using HarmonyLib;
namespace OC2Haptic.Hooks
{
    internal sealed class RoundCueHooks:IDisposable
    {
        private readonly Harmony owner=new Harmony("dev.oc2haptic.feedback.round-cues");
        private readonly ManualLogSource log;
        internal RoundCueHooks(ManualLogSource log){this.log=log;}
        internal void Install()
        {
            if(typeof(ClientCampaignFlowController).Assembly.ManifestModule.ModuleVersionId!=new Guid("114d606a-29d5-472c-8ebe-c2c20fbe3be3"))
            {log.LogWarning("Round cue hooks unavailable: uninspected game assembly.");return;}
            try
            {
                owner.Patch(AccessTools.Method(typeof(ClientCampaignFlowController),"OnUpdateInRound"),postfix:new HarmonyMethod(typeof(RoundCueHooks),"Updated"));
                owner.Patch(AccessTools.Method(typeof(ClientCampaignFlowController),"RunLevelOutro"),prefix:new HarmonyMethod(typeof(RoundCueHooks),"Ending"));
                log.LogInfo("Candidate round cue hooks installed; native countdown/outro validation pending.");
            }
            catch{owner.UnpatchSelf();throw;}
        }
        private static void Updated(ClientCampaignFlowController __instance){Observe(__instance,false);}
        private static void Ending(ClientCampaignFlowController __instance){Observe(__instance,true);}
        private static void Observe(ClientCampaignFlowController flow,bool ending)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try{plugin.ObserveRoundCue(flow,ending);}
            catch(Exception error){plugin.StopFaultedRoundCues(error);}
        }
        public void Dispose(){owner.UnpatchSelf();}
    }
}
