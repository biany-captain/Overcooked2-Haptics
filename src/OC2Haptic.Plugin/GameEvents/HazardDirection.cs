using System;
using System.Reflection;
using HarmonyLib;
using OC2Haptic.Core;
using UnityEngine;
namespace OC2Haptic.GameEvents
{
    internal static class HazardDirection
    {
        private static readonly FieldInfo MultiplayerView=AccessTools.Field(typeof(MultiplayerCamera),"m_camera");
        private static readonly FieldInfo SingleFollow=AccessTools.Field(typeof(SingleplayerCamera),"m_followCamera");
        internal static HapticSide Read(Component hazard,int boundPad)
        {
            if(hazard==null || boundPad<0 || !PlayerInputLookup.IsAwake())return HapticSide.Center;
            var providers=PlayerIDProvider.s_AllProviders;if(providers==null)return HapticSide.Center;
            PlayerControls chef=null;
            var managers=UnityEngine.Object.FindObjectsOfType<PlayerSwitchingManager>();
            if(managers.Length!=1)return HapticSide.Center;
            for(int i=0;i<providers.Count;i++)
            {
                var identity=providers._items[i];if(identity==null || !identity.IsLocallyControlled())continue;
                var controls=identity.GetComponent<PlayerControls>();
                if(controls==null || controls.ControlScheme==null || !controls.isActiveAndEnabled)continue;
                var player=controls.ControlScheme.Player;var pad=PlayerInputLookup.GetPadForPlayer(player);
                if((int)pad!=boundPad || PCPadInputProvider.IsKeyboard(pad) || managers[0].SelectedAvatar(player)!=controls)continue;
                if(chef!=null && chef!=controls)return HapticSide.Center;chef=controls;
            }
            if(chef==null)return HapticSide.Center;
            Camera camera=null;
            foreach(var rig in UnityEngine.Object.FindObjectsOfType<MultiplayerCamera>())
                if(rig.isActiveAndEnabled && !AddCamera(ref camera,MultiplayerView.GetValue(rig) as Camera))return HapticSide.Center;
            foreach(var rig in UnityEngine.Object.FindObjectsOfType<SingleplayerCamera>())
                if(rig.isActiveAndEnabled)
                {
                    var follow=SingleFollow.GetValue(rig) as FollowCamera;
                    if(follow!=null && !AddCamera(ref camera,follow.GetComponent<Camera>()))return HapticSide.Center;
                }
            if(camera==null)return HapticSide.Center;
            Vector3 origin=camera.WorldToViewportPoint(chef.transform.position),target=camera.WorldToViewportPoint(hazard.transform.position);
            if(origin.z<=0 || target.z<=0)return HapticSide.Center;
            return HapticPresentation.SideOf(target.x-origin.x);
        }
        private static bool AddCamera(ref Camera selected,Camera candidate)
        {
            if(candidate==null || !candidate.isActiveAndEnabled)return true;
            if(selected!=null && selected!=candidate)return false;selected=candidate;return true;
        }
    }
}
