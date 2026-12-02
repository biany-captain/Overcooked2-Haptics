using System;
using BepInEx.Logging;
using HarmonyLib;
using OC2Haptic.Core;
using OC2Haptic.GameEvents;
using UnityEngine;

namespace OC2Haptic.Hooks
{
    internal sealed class CatchHooks : IDisposable
    {
        private readonly Harmony harmony = new Harmony("dev.oc2haptic.feedback.catch");
        private readonly ManualLogSource log;
        private bool installed;
        internal CatchHooks(ManualLogSource log) { this.log = log; }

        internal void Install()
        {
            try
            {
                Type type=AccessTools.TypeByName("ServerAttachmentCatcher");
                var server=type==null?null:AccessTools.Method(type,"HandleCatch",new[]{typeof(ICatchable),typeof(Vector2)});
                bool serverApi=server!=null && AccessTools.Field(type,"m_carrier")!=null;
                Type clientType=AccessTools.TypeByName("ClientPlayerControlsImpl_Default");
                var client=clientType==null?null:AccessTools.Method(clientType,"ApplyServerEvent",new[]{typeof(Team17.Online.Multiplayer.Messaging.Serialisable)});
                bool pinned=clientType!=null && clientType.Assembly.ManifestModule.ModuleVersionId==new Guid("114d606a-29d5-472c-8ebe-c2c20fbe3be3");
                var source=CatchSourcePolicy.Select(pinned,client!=null,serverApi);
                if(source==CatchHookSource.Unavailable)
                {log.LogWarning("CatchSuccess Hook Unavailable: no verified client or existing server API.");return;}
                installed = true;
                if(source==CatchHookSource.ClientConfirmation)
                {
                    harmony.Patch(client,postfix:new HarmonyMethod(typeof(CatchHooks),"ClientPostfix"));
                    log.LogInfo("CatchSuccess candidate Hook installed: ClientPlayerControlsImpl_Default.ApplyServerEvent Catch confirmation; server Hook not installed; native validation pending.");
                }
                else
                {
                    harmony.Patch(server,postfix:new HarmonyMethod(typeof(CatchHooks),"Postfix"));
                    log.LogInfo("CatchSuccess server fallback installed: ServerAttachmentCatcher.HandleCatch; no guest support claimed.");
                }
            }
            catch (Exception error)
            {
                log.LogError("CatchSuccess Hook Unavailable: " + error);
                Dispose();
            }
        }

        private static void ClientPostfix(object __instance,object __0)
        {
            var plugin=HapticPlugin.Current;if(plugin==null)return;
            try
            {
                int entity;
                if(CatchMessageReader.TryRead(__0 as Team17.Online.Multiplayer.Messaging.Serialisable,out entity))
                    plugin.ObserveCatch(__instance as Component,entity,"ClientPlayerControlsImpl_Default.ApplyServerEvent:Catch");
            }
            catch(Exception error){plugin.StopFaultedEvent(GameEventType.CatchSuccess,error);}
        }

        private static void Postfix(object __instance, object __0, object ___m_carrier)
        {
            HapticPlugin plugin = HapticPlugin.Current;
            if (plugin == null) return;
            try
            {
                var catchable = __0 as ICatchable;
                var carrier = ___m_carrier as ServerPlayerAttachmentCarrier;
                if (catchable == null || carrier == null) return;
                GameObject item = catchable.AccessGameObject();
                if (item == null || carrier.InspectCarriedItem() != item) return;
                plugin.ObserveCatch(__instance as Component, item);
            }
            catch (Exception error) { plugin.StopFaultedEvent(GameEventType.CatchSuccess, error); }
        }

        public void Dispose()
        {
            if (!installed) return;
            harmony.UnpatchSelf();
            installed = false;
        }
    }
}
