using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;

namespace OC2Haptic.Hooks
{
    internal sealed class OrderWarningHooks:IDisposable
    {
        private readonly ManualLogSource log;
        private readonly Harmony owner=new Harmony("dev.oc2haptic.feedback.order-warning");
        internal OrderWarningHooks(ManualLogSource log){this.log=log;}
        internal void Install()
        {
            if(typeof(RecipeFlowGUI).Assembly.ManifestModule.ModuleVersionId!=new Guid("114d606a-29d5-472c-8ebe-c2c20fbe3be3"))
            {log.LogWarning("Order warning unavailable: game assembly is not the inspected build.");return;}
            var initialise=AccessTools.Method(typeof(ClientTeamMonitor),"Initialise",new[]{typeof(TeamMonitor),typeof(TeamID),typeof(ClientOrderControllerBuilder)});
            var timers=AccessTools.Method(typeof(RecipeFlowGUI),"UpdateTimers",new[]{typeof(float)});
            var remove=AccessTools.Method(typeof(RecipeFlowGUI),"RemoveElement",new[]{typeof(RecipeFlowGUI.ElementToken),typeof(WidgetAnimation)});
            if(initialise==null || timers==null || remove==null || AccessTools.Field(typeof(RecipeFlowGUI),"m_widgets")==null)
            {log.LogWarning("Order warning unavailable: required native team/timer/removal API missing.");return;}
            try
            {
                owner.Patch(initialise,postfix:new HarmonyMethod(typeof(OrderWarningHooks),"Initialised"));
                owner.Patch(timers,postfix:new HarmonyMethod(typeof(OrderWarningHooks),"TimersUpdated"));
                owner.Patch(remove,prefix:new HarmonyMethod(typeof(OrderWarningHooks),"BeforeRemove"),postfix:new HarmonyMethod(typeof(OrderWarningHooks),"Removed"));
                log.LogInfo("Candidate order-warning hooks installed: explicit team registration, native HUD timer, confirmed removal; native validation pending.");
            }
            catch(Exception error)
            {log.LogError("Order warning hooks unavailable; other events continue: "+error);Dispose();}
        }
        private static void Initialised(ClientTeamMonitor __instance,TeamMonitor __0,TeamID __1)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try{if(__0!=null)plugin.RegisterOrderWarningSource(__0.m_recipeBarUIController,__instance.OrdersController,(int)__1);}
            catch(Exception error){plugin.StopFaultedOrderWarnings(error);}
        }
        private static void TimersUpdated(RecipeFlowGUI __instance,float __0,List<RecipeFlowGUI.RecipeWidgetData> ___m_widgets)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try{plugin.ObserveOrderTimers(__instance,___m_widgets,__0);}
            catch(Exception error){plugin.StopFaultedOrderWarnings(error);}
        }
        private static void BeforeRemove(RecipeFlowGUI __instance,RecipeFlowGUI.ElementToken __0,ref RecipeFlowGUI.RecipeWidgetData __state)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try{__state=__instance.GetData(__0);}
            catch(Exception error){plugin.StopFaultedOrderWarnings(error);}
        }
        private static void Removed(RecipeFlowGUI __instance,RecipeFlowGUI.RecipeWidgetData __state,List<RecipeFlowGUI.RecipeWidgetData> ___m_widgets)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try{if(__state!=null && !___m_widgets.Contains(__state))plugin.RemoveOrderWarning(__instance,__state.m_order);}
            catch(Exception error){plugin.StopFaultedOrderWarnings(error);}
        }
        public void Dispose(){owner.UnpatchSelf();}
    }
}
