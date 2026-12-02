using System;
using System.Collections.Generic;
using System.Reflection;
using OC2Haptic.Core;
using OC2Haptic.GameEvents;

internal static class Program
{
    private static int Main()
    {
        var tests = new Dictionary<string, Action>
        {
            { "missing progress/directory produces unavailable level without game lookup", MissingDirectory },
            { "selected variant resolves actual level by identity", SelectedVariant },
            { "missing PC star boundaries remain unavailable", MissingBoundaries },
            { "actual PC score getters retain NGP gate", ActualBoundaries },
            { "unchanged client state cannot hide a differing payload", MismatchMustLog },
            { "candidate client hazard signatures and cooking state data exist", HazardSignatures },
            { "actual music and SFX mixer controls have separate names", MusicControls },
            { "actual game audio sources use known shared parent and music group", MusicSourceBindings },
            { "campaign BGM has a separate native persistent registry and pure audio getter", PersistentMusicBindings },
            { "personal attribution probe has actual chef item and delivery station fields", PersonalAttributionSignatures },
            { "actual local placement sends the typed chef and station request", PersonalPlacementSignature },
            { "failed kitchen observation never reads unsent stale Unity station or success fields", FailedKitchenObservation }
            ,{ "order warning reads registered team HUD lifetime without independent timer", OrderWarningSignatures }
            ,{ "catch message reader rejects unrelated events and zero item identity", CatchMessages }
            ,{ "native catch confirmation follows handling and enters the client catch branch", CatchConfirmationContract }
            ,{ "binding menu can check input lookup readiness before reading local chef pads", BindingSourceContract }
            ,{ "round cues read pre-finalise native timer and finished state contracts", RoundCueContracts }
            ,{ "direction cues require selected chef and native gameplay camera contracts", DirectionContracts }
        };
        int failed = 0;
        foreach (var test in tests)
        {
            try { test.Value(); Console.WriteLine("PASS " + test.Key); }
            catch (Exception error) { failed++; Console.WriteLine("FAIL " + test.Key + ": " + error.GetBaseException().Message); }
        }
        Console.WriteLine("RESULT " + (tests.Count - failed) + "/" + tests.Count + " probe integration passed");
        return failed == 0 ? 0 : 1;
    }
    private static void MusicControls()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Check(typeof(AudioManager).GetField("m_audioMixer",flags)!=null);
        foreach(string name in new[]{"MusicVolume","SFXVolume"})
        {
            Type type=typeof(AudioManager).Assembly.GetType(name,true);
            var getter=type.GetProperty("MixerControlName",flags).GetGetMethod(true);
            byte[] body=getter.GetMethodBody().GetILAsByteArray();
            Check(body.Length==6 && body[0]==0x72 && body[5]==0x2a && getter.Module.ResolveString(BitConverter.ToInt32(body,1))==name);
        }
    }
    private static void DirectionContracts()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Check(typeof(PlayerSwitchingManager).GetMethod("SelectedAvatar",flags,null,new[]{typeof(PlayerInputLookup.Player)},null).ReturnType==typeof(PlayerControls));
        Check(typeof(MultiplayerCamera).GetField("m_camera",flags).FieldType==typeof(UnityEngine.Camera));
        Check(typeof(SingleplayerCamera).GetField("m_followCamera",flags).FieldType==typeof(FollowCamera));
    }
    private static void RoundCueContracts()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Check(typeof(ClientRoundTimer).GetField("m_timeLimit",flags).FieldType==typeof(float));
        Check(typeof(ClientRoundTimer).GetField("m_roundTimer",flags).FieldType==typeof(float));
        Check(typeof(ClientFlowControllerBase).GetField("m_isFinished",flags).FieldType==typeof(bool));
        Check(typeof(ClientCampaignFlowController).GetMethod("GetStarRating",flags,null,new[]{typeof(int)},null).ReturnType==typeof(int));
        using(var assembly=Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(PlayerControls).Assembly.Location))
        {
            var flow=assembly.MainModule.GetType("ClientCampaignFlowController");
            Mono.Cecil.MethodDefinition outro=null;
            foreach(var method in flow.Methods)if(method.Name=="RunLevelOutro")outro=method;
            Check(outro!=null && outro.Body.Instructions[1].Operand is Mono.Cecil.MethodReference &&
                ((Mono.Cecil.MethodReference)outro.Body.Instructions[1].Operand).Name=="FinaliseRoundTimer");
            foreach(string name in new[]{"ClientRoundTimer","ClientModifiableRoundTimer"})
            {
                var timer=assembly.MainModule.GetType(name);Mono.Cecil.MethodDefinition update=null;
                foreach(var method in timer.Methods)if(method.Name=="Update")update=method;
                bool publishes=false,clockOperation=false;
                foreach(var instruction in update.Body.Instructions)
                {
                    var call=instruction.Operand as Mono.Cecil.MethodReference;
                    if(call!=null && call.DeclaringType.Name=="DataStore" && call.Name=="Write")publishes=true;
                    if(instruction.OpCode.Code==(name=="ClientRoundTimer"?Mono.Cecil.Cil.Code.Add:Mono.Cecil.Cil.Code.Sub))clockOperation=true;
                }
                Check(publishes && clockOperation);
            }
        }
    }
    private static void BindingSourceContract()
    {
        var flags=BindingFlags.Static|BindingFlags.Public;
        Check(typeof(PlayerInputLookup).GetMethod("IsAwake",flags,null,Type.EmptyTypes,null).ReturnType==typeof(bool));
        Check(typeof(PlayerInputLookup).GetMethod("GetPadForPlayer",flags,null,new[]{typeof(PlayerInputLookup.Player)},null).ReturnType==typeof(ControlPadInput.PadNum));
        var instance=BindingFlags.Instance|BindingFlags.Public;
        Check(typeof(PlayerIDProvider).GetMethod("IsLocallyControlled",instance,null,Type.EmptyTypes,null).ReturnType==typeof(bool));
        Check(typeof(PlayerIDProvider).GetMethod("GetID",instance,null,Type.EmptyTypes,null).ReturnType==typeof(PlayerInputLookup.Player));
        Check(typeof(PlayerIDProvider).GetMethod("GetTeam",instance,null,Type.EmptyTypes,null).ReturnType==typeof(TeamID));
    }
    private static void CatchMessages()
    {
        int item;
        Check(!CatchMessageReader.TryRead(null,out item) && item==0);
        Check(!CatchMessageReader.TryRead(new ChefCarryMessage(),out item) && item==0);
        foreach(InputEventMessage.InputEventType type in Enum.GetValues(typeof(InputEventMessage.InputEventType)))
        {
            var message=new InputEventMessage(type){entityId=123};
            Check(CatchMessageReader.TryRead(message,out item)==(type==InputEventMessage.InputEventType.Catch));
            Check(item==(type==InputEventMessage.InputEventType.Catch?123:0));
        }
        Check(!CatchMessageReader.TryRead(new InputEventMessage(InputEventMessage.InputEventType.Catch),out item) && item==0);
        Check(!CatchMessageReader.TryRead(new InputEventMessage((InputEventMessage.InputEventType)255){entityId=123},out item) && item==0);
        Check(CatchMessageReader.TryRead(new InputEventMessage(InputEventMessage.InputEventType.Catch){entityId=uint.MaxValue},out item) && item==-1);
    }
    private static void CatchConfirmationContract()
    {
        using(var assembly=Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(PlayerControls).Assembly.Location))
        {
            Check(assembly.MainModule.Mvid==new Guid("114d606a-29d5-472c-8ebe-c2c20fbe3be3"));
            var server=assembly.MainModule.GetType("ServerPlayerControlsImpl_Default");
            Mono.Cecil.MethodDefinition update=null;
            foreach(var method in server.Methods)if(method.Name=="Update_Catch")update=method;
            int handle=-1,create=-1,send=-1;
            var instructions=update.Body.Instructions;
            for(int i=0;i<instructions.Count;i++)
            {
                var call=instructions[i].Operand as Mono.Cecil.MethodReference;if(call==null)continue;
                if(call.DeclaringType.Name=="IHandleCatch" && call.Name=="HandleCatch")handle=i;
                if(call.DeclaringType.Name=="InputEventMessage" && call.Name==".ctor")
                {create=i;Check(instructions[i-1].OpCode.Code==Mono.Cecil.Cil.Code.Ldc_I4_2);}
                if(call.Name=="SendServerEvent")send=i;
            }
            Check(handle>=0 && create>handle && send>create && (int)InputEventMessage.InputEventType.Catch==2);
            var client=assembly.MainModule.GetType("ClientPlayerControlsImpl_Default");
            Mono.Cecil.MethodDefinition apply=null;
            foreach(var method in client.Methods)if(method.Name=="ApplyServerEvent")apply=method;
            Mono.Cecil.Cil.Instruction target=null;
            foreach(var instruction in apply.Body.Instructions)
                if(instruction.OpCode.Code==Mono.Cecil.Cil.Code.Switch)target=((Mono.Cecil.Cil.Instruction[])instruction.Operand)[2];
            Check(target!=null && target.Next!=null);
            var catchCall=target.Next.Operand as Mono.Cecil.MethodReference;
            Check(catchCall!=null && catchCall.Name=="DoCatch" && catchCall.DeclaringType.Name=="ClientPlayerControlsImpl_Default");
        }
    }
    private static void OrderWarningSignatures()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var monitor=typeof(ClientTeamMonitor);
        Check(monitor.GetMethod("Initialise",flags,null,new[]{typeof(TeamMonitor),typeof(TeamID),typeof(ClientOrderControllerBuilder)},null)!=null);
        Check(monitor.GetProperty("OrdersController",flags).PropertyType==typeof(ClientOrderControllerBase));
        Check(typeof(TeamMonitor).GetField("m_recipeBarUIController",flags).FieldType==typeof(RecipeFlowGUI));
        Check(typeof(ClientOrderControllerBase).GetProperty("EnableOrderExpiration",flags).PropertyType==typeof(bool));
        var gui=typeof(RecipeFlowGUI);var data=typeof(RecipeFlowGUI.RecipeWidgetData);
        Check(gui.GetField("m_widgets",flags).FieldType==typeof(List<RecipeFlowGUI.RecipeWidgetData>));
        Check(data.GetField("m_widget",flags).FieldType==typeof(RecipeWidgetUIController) && data.GetField("m_timeLimit",flags).FieldType==typeof(float));
        Check(data.GetField("m_order",flags).FieldType==typeof(int));
        Check(gui.GetMethod("UpdateTimers",flags,null,new[]{typeof(float)},null)!=null);
        Check(gui.GetMethod("RemoveElement",flags,null,new[]{typeof(RecipeFlowGUI.ElementToken),typeof(WidgetAnimation)},null)!=null);
        Check(typeof(RecipeWidgetUIController).GetMethod("GetTimePropRemaining",flags,null,Type.EmptyTypes,null).ReturnType==typeof(float));
        Check(gui.Assembly.ManifestModule.ModuleVersionId==new Guid("114d606a-29d5-472c-8ebe-c2c20fbe3be3"));
    }
    private static void MusicSourceBindings()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(AudioManager);
        Check(type.GetField("m_sharedSource",flags).FieldType.FullName=="UnityEngine.GameObject");
        Check(type.GetField("m_musAudioGroup",flags).FieldType.FullName=="UnityEngine.Audio.AudioMixerGroup");
        var group=type.GetNestedType("AudioGroup",BindingFlags.Public|BindingFlags.NonPublic);
        var method=type.GetMethod("AddSource",flags,null,new[]{group,typeof(int)},null);
        byte[] body=method.GetMethodBody().GetILAsByteArray();
        Check(body.Length>=6 && body[1]==0x7b && method.Module.ResolveField(BitConverter.ToInt32(body,2)).Name=="m_sharedSource");
    }
    private static void PersistentMusicBindings()
    {
        var flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(PersistentMusic);
        Check(type.GetField("s_allmusic",flags).FieldType==typeof(PersistentMusic[]));
        Check(typeof(CampaignAudioManager).GetField("m_musicObject",flags).FieldType==type);
        var getter=type.GetMethod("GetAudioSource",flags);
        Check(getter.ReturnType.FullName=="UnityEngine.AudioSource");
        var body=getter.GetMethodBody().GetILAsByteArray();
        Check(body.Length==7 && body[0]==0x02 && body[1]==0x7b && body[6]==0x2a &&
            getter.Module.ResolveField(BitConverter.ToInt32(body,2)).Name=="m_audioSource");
    }
    private static void PersonalAttributionSignatures()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var serialisable=typeof(Team17.Online.Multiplayer.Messaging.Serialisable);
        Check(typeof(ClientPlayerAttachmentCarrier).GetMethod("ApplyServerEvent",flags,null,new[]{serialisable},null)!=null);
        Check(typeof(ClientPlayerAttachmentCarrier).GetMethod("InspectCarriedItem",flags,null,new[]{typeof(PlayerAttachTarget)},null).ReturnType==typeof(UnityEngine.GameObject));
        Check(typeof(ChefCarryMessage).GetField("m_carriableItem").FieldType==typeof(uint));
        Check(typeof(ChefCarryMessage).GetField("m_playerAttachTarget").FieldType==typeof(PlayerAttachTarget));
        Check(typeof(ClientPlateStation).GetMethod("ApplyServerEvent",flags,null,new[]{serialisable},null)!=null);
        Check(typeof(PlateStationMessage).GetField("m_delivered").FieldType==typeof(UnityEngine.GameObject));
        Check(typeof(PlateStationMessage).GetField("m_success").FieldType==typeof(bool));
        Check(typeof(KitchenFlowMessage).GetField("m_plateStation").FieldType==typeof(UnityEngine.GameObject));
    }
    private static void PersonalPlacementSignature()
    {
        var flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(Team17.Online.Multiplayer.Messaging.ChefEventMessage.ChefEventType);
        Check((int)Team17.Online.Multiplayer.Messaging.ChefEventMessage.ChefEventType.Place==1);
        Check((int)Team17.Online.Multiplayer.Messaging.ChefEventMessage.ChefEventType.Take==2);
        var messenger=typeof(GameUtils).Assembly.GetType("ClientMessenger",true);
        Check(messenger.GetMethod("ChefEventMessage",flags,null,new[]{type,typeof(UnityEngine.GameObject),typeof(UnityEngine.MonoBehaviour)},null)!=null);
        Check(typeof(PlayerControlsHelper).GetMethod("PlaceHeldItem_Client",flags,null,new[]{typeof(PlayerControls)},null)!=null);
        Check(typeof(ClientPlayerAttachmentCarrier).GetMethod("InspectCarriedItem",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null).ReturnType==typeof(UnityEngine.GameObject));
    }
    private static void FailedKitchenObservation()
    {
        // Failure wire payload omits these fields. A stale Unity reference must not be touched.
        var message=new KitchenFlowMessage();
        message.m_msgType=KitchenFlowMessage.MsgType.Delivery;message.m_teamID=TeamID.One;message.m_success=false;
        message.m_plateStation=(UnityEngine.GameObject)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(UnityEngine.GameObject));
        message.m_orderID.m_id=777;message.m_wasCombo=true;message.m_tip=63;
        var observation=new ScoreSourceProbe.Observation(1,1,1,0,message,null,null,null);
        Check(observation.StationId==0 && observation.OrderId==0 && !observation.WasCombo && observation.Tip==0);
    }
    private static void MissingDirectory()
    {
        Check(ScoreProbeMetadata.FindLevelId(null, new SceneDirectoryData.PerPlayerCountDirectoryEntry()) == -1);
        Check(ScoreProbeMetadata.FindLevelId(new SceneDirectoryData.SceneDirectoryEntry[0], null) == -1);
    }
    private static void SelectedVariant()
    {
        var selected = new SceneDirectoryData.PerPlayerCountDirectoryEntry();
        var scenes = new[] { null, new SceneDirectoryData.SceneDirectoryEntry { SceneVarients = null },
            new SceneDirectoryData.SceneDirectoryEntry { SceneVarients = new[] { selected } } };
        Check(ScoreProbeMetadata.FindLevelId(scenes, selected) == 2);
        Check(ScoreProbeMetadata.FindLevelId(scenes, new SceneDirectoryData.PerPlayerCountDirectoryEntry()) == -1);
    }
    private static void MissingBoundaries()
    {
        var variant = new SceneDirectoryData.PerPlayerCountDirectoryEntry();
        PcField().SetValue(variant, null);
        ScoreThresholds thresholds; string raw;
        Check(!ScoreProbeMetadata.TryReadThresholds(variant, true, out thresholds, out raw));
        Check(thresholds == null && raw == "Unavailable");
    }
    private static void ActualBoundaries()
    {
        var variant = new SceneDirectoryData.PerPlayerCountDirectoryEntry();
        PcField().SetValue(variant, new SceneDirectoryData.StarBoundaries
            { m_OneStarScore = 100, m_TwoStarScore = 200, m_ThreeStarScore = 300, m_FourStarScore = 500 });
        ScoreThresholds thresholds; string raw;
        Check(ScoreProbeMetadata.TryReadThresholds(variant, false, out thresholds, out raw) && thresholds.Count == 3);
        Check(ScoreProbeMetadata.TryReadThresholds(variant, true, out thresholds, out raw) && thresholds.At(3) == 500);
    }
    private static void MismatchMustLog()
    {
        Check(ScoreSourceProbe.ShouldLog(true, true, false));
        Check(!ScoreSourceProbe.ShouldLog(true, true, true));
        Check(ScoreSourceProbe.ShouldLog(false, true, true));
    }
    private static void HazardSignatures()
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Check(typeof(ClientFlammable).GetMethod("Ignite",flags,null,Type.EmptyTypes,null)!=null);
        Check(typeof(ClientFlammable).GetMethod("Extinguish",flags,null,new[]{typeof(bool),typeof(bool)},null)!=null);
        Check(typeof(CookingStateMessage).GetField("m_cookingState").FieldType==typeof(CookingUIController.State));
        Check((int)CookingUIController.State.OverDoing==3 && (int)CookingUIController.State.Ruined==4);
    }
    private static FieldInfo PcField()
    {
        return typeof(SceneDirectoryData.PerPlayerCountDirectoryEntry).GetField("m_PCStarBoundaries",
            BindingFlags.Instance | BindingFlags.NonPublic);
    }
    private static void Check(bool condition) { if (!condition) throw new Exception("unexpected probe boundary result"); }
}
