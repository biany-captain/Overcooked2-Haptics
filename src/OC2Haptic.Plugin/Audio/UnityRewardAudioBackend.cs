using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using OC2Haptic.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace OC2Haptic.Audio
{
    internal sealed class UnityRewardAudioBackend : IRewardAudioBackend, IDisposable
    {
        private readonly Action<string> log;
        private readonly Func<bool> manualPreview;
        private readonly Func<string> selectedPack;
        private readonly Func<string> thirdPath,fourthPath;
        private readonly int mainThread=Thread.CurrentThread.ManagedThreadId;
        private readonly Dictionary<string,PreparedPack> prepared=new Dictionary<string,PreparedPack>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> unavailable=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly FieldInfo sfxGroup=typeof(AudioManager).GetField("m_sfxAudioGroup",BindingFlags.Instance|BindingFlags.NonPublic);
        private GameObject audioObject;
        private AudioSource source;
        private bool faulted;
        private int playingStar;
        private double playStartedAt;
        private float probeAt;
        private bool probePending;
        private readonly GameMusicMute gameMusic;
        internal RewardSoundPack[] Packs {get;private set;}
        internal UnityRewardAudioBackend(Action<string> log,Func<bool> manualPreview,Func<string> selectedPack,Func<string> thirdPath,Func<string> fourthPath)
        {this.log=log;this.manualPreview=manualPreview;this.selectedPack=selectedPack;this.thirdPath=thirdPath;this.fourthPath=fourthPath;gameMusic=new GameMusicMute(log);}

        internal void Prepare(string root)
        {
            var choices=new List<RewardSoundPack>{RewardSoundPack.Custom(thirdPath(),fourthPath())};
            choices.AddRange(RewardSoundPack.Discover(root,log));Packs=choices.ToArray();
            foreach(var pack in Packs)
            {
                var loaded=new PreparedPack();prepared.Add(pack.Id,loaded);
                for(int star=3;star<=4;star++)
                {
                    if(star==3 && pack.Id!=RewardSoundPack.CustomStarId)continue;
                    try
                    {
                        PcmWaveData pcm;
                        string path=pack.FileFor(star);
                        if(!Path.IsPathRooted(path))path=Path.Combine(root,path);
                        using(var file=File.OpenRead(path))pcm=PcmWaveReader.Read(file);
                        if(!StarAudioPolicy.DurationAllowed(star,pcm.DurationMs,pack.Id!=RewardSoundPack.CustomStarId))
                            throw new FormatException("Audio duration does not match the selected v1.7 star policy.");
                        if(star==3 && (pcm.DurationMs<800 || pcm.DurationMs>1300))
                            log("Custom third-star audio outside recommended0.8-1.3s; retained | durationMs="+pcm.DurationMs);
                        loaded.Clips[star-1]=Upload(pack.Id,star,pcm.Samples,pcm.Channels,pcm.SampleRate);
                        loaded.Durations[star-1]=pcm.DurationMs;
                        log("Reward audio prepared | pack="+pack.Id+" star="+star+" durationMs="+pcm.DurationMs+" rate="+pcm.SampleRate+" channels="+pcm.Channels);
                    }
                    catch(Exception error){log("Reward audio asset unavailable; haptics continue | pack="+pack.Id+" star="+star+" reason="+error.Message);}
                }
            }
        }
        private AudioClip Upload(string pack,int star,float[] pcm,int channels,int rate)
        {
            RequireMainThread();
            var clip=AudioClip.Create("OC2Haptic."+pack+"."+star,pcm.Length/channels,channels,rate,false);
            if(clip.SetData(pcm,0))return clip;
            UnityEngine.Object.Destroy(clip);throw new InvalidOperationException("PCM upload failed.");
        }
        internal int DurationMs(int star)
        {PreparedPack pack;return StarAudioPolicy.CanPlay(star) && prepared.TryGetValue(PackFor(star),out pack)?pack.Durations[star-1]:0;}
        private string PackFor(int star){return star==3?RewardSoundPack.CustomStarId:selectedPack();}
        public bool Play(int star,float volume)
        {
            if(faulted || !StarAudioPolicy.CanPlay(star))return false;
            PreparedPack pack;string id=PackFor(star);
            if(!prepared.TryGetValue(id,out pack) || pack.Clips[star-1]==null)
            {
                if(unavailable.Add(id+":"+star))log("Selected reward audio unavailable; haptics continue | pack="+id+" star="+star);
                return false;
            }
            try
            {
                RequireMainThread();
                AudioManager manager=GameUtils.RequestManager<AudioManager>();
                AudioMixerGroup group=manager==null || sfxGroup==null?null:sfxGroup.GetValue(manager) as AudioMixerGroup;
                if(group==null){if(unavailable.Add("mixer"))log("Reward audio unavailable: game's SFX mixer is not ready; haptics continue.");return false;}
                if(source==null)
                {
                    audioObject=new GameObject("OC2Haptic.RewardAudio");UnityEngine.Object.DontDestroyOnLoad(audioObject);
                    source=audioObject.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;
                    source.spatialBlend=0;source.volume=1;source.ignoreListenerVolume=false;
                }
                source.outputAudioMixerGroup=group;source.ignoreListenerPause=manualPreview();
                Stop();source.PlayOneShot(pack.Clips[star-1],RewardOutput.SafeVolume(volume));playingStar=star;
                playStartedAt=Time.realtimeSinceStartup*1000d;probeAt=Time.realtimeSinceStartup+.1f;probePending=true;
                if(star==4)gameMusic.Begin(manager,group);
                log("Reward audio | pack="+id+" star="+star+" durationMs="+pack.Durations[star-1]+" volume="+volume+" manual="+manualPreview()+" accepted=True");
                LogState("start");
                return true;
            }
            catch(Exception error){faulted=true;Stop();log("Reward audio disabled; haptics continue: "+error);return false;}
        }
        private void RequireMainThread()
        {if(Thread.CurrentThread.ManagedThreadId!=mainThread)throw new InvalidOperationException("Reward audio requires Unity main thread.");}
        internal void TickMusic()
        {
            if(probePending && Time.realtimeSinceStartup>=probeAt){probePending=false;LogState("check100ms");}
            if(playingStar==4 && source!=null && source.isPlaying)gameMusic.Tick();else gameMusic.Idle();
        }
        private void LogState(string phase)
        {
            if(source==null)return;
            var group=source.outputAudioMixerGroup;float sfxDb=0;
            bool hasSfx=group!=null && group.audioMixer!=null && group.audioMixer.GetFloat("SFXVolume",out sfxDb);
            log("Reward audio state | phase="+phase+" star="+playingStar+" elapsedMs="+(Time.realtimeSinceStartup*1000d-playStartedAt)+
                " playing="+source.isPlaying+" muted="+source.mute+" enabled="+source.enabled+" sourceVolume="+source.volume+
                " listenerPaused="+AudioListener.pause+" listenerVolume="+AudioListener.volume+" sfxDb="+(hasSfx?sfxDb.ToString():"unavailable"));
        }
        internal void SetMusicFocus(bool focused){gameMusic.SetFocused(focused);}
        public void Stop()
        {
            int previous=playingStar;bool wasPlaying=source!=null && source.isPlaying;
            double elapsed=Time.realtimeSinceStartup*1000d-playStartedAt;
            probePending=false;if(source!=null)source.Stop();playingStar=0;gameMusic.End();
            if(previous!=0)log("Reward audio stop-request | star="+previous+" elapsedMs="+elapsed+" wasPlaying="+wasPlaying);
        }
        private static void DestroyClips(PreparedPack pack)
        {foreach(var clip in pack.Clips)if(clip!=null)UnityEngine.Object.Destroy(clip);Array.Clear(pack.Clips,0,4);Array.Clear(pack.Durations,0,4);}
        public void Dispose(){Stop();foreach(var pack in prepared.Values)DestroyClips(pack);if(audioObject!=null)UnityEngine.Object.Destroy(audioObject);}
        private sealed class PreparedPack{internal readonly AudioClip[] Clips=new AudioClip[4];internal readonly int[] Durations=new int[4];}
    }
}
