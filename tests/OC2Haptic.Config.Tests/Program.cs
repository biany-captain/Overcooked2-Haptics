using System;
using System.IO;
using BepInEx.Configuration;
using OC2Haptic.Config;
using OC2Haptic.Core;
using UnityEngine;

internal static class Program
{
    private static int Main(string[] args)
    {
        string root = args[0]; Directory.CreateDirectory(root);
        string[] content = { "", "[Hotkeys]\nTestRumble = None\n", "[Hotkeys]\nTestRumble = F7\n",
            "[Hotkeys]\nTestRumble = None\nOpenMenu = F8\n" };
        KeyCode[] expected = { KeyCode.F6, KeyCode.None, KeyCode.F7, KeyCode.F8 };
        int failed = 0;
        for (int index = 0; index < content.Length; index++)
        {
            string path = Path.Combine(root, "migration-" + index + ".cfg"); File.WriteAllText(path, content[index]);
            var settings = new HapticConfig(new ConfigFile(path, false));
            if (settings.MenuKey.Value != expected[index])
            { failed++; Console.WriteLine("FAIL migration " + index + " expected=" + expected[index] + " actual=" + settings.MenuKey.Value); }
            else Console.WriteLine("PASS migration " + index + " -> " + expected[index]);
        }
        string[] deliveryConfigs={"[Events]\nDeliverySuccess = false\n", "[Events]\nDeliverySuccess = false\nDeliveryOrdered = true\n"};
        for(int i=0;i<deliveryConfigs.Length;i++)
        {
            string path=Path.Combine(root,"delivery-"+i+".cfg");File.WriteAllText(path,deliveryConfigs[i]);
            var settings=new HapticConfig(new ConfigFile(path,false));
            bool correct=settings.IsEventEnabled(GameEventType.DeliveryOrdered)==(i==1) && !settings.IsEventEnabled(GameEventType.DeliveryOutOfOrder) &&
                !settings.IsEventEnabled(GameEventType.DeliveryUnclassified) && !HasSetting(path,"Events","DeliverySuccess");
            if(!correct){failed++;Console.WriteLine("FAIL legacy coarse preference migrates to cfg event switches "+i);}else Console.WriteLine("PASS legacy coarse preference migrates to cfg event switches "+i);
        }
        string gainPath=Path.Combine(root,"gain-preserve.cfg");
        File.WriteAllText(gainPath,"[General]\nMasterIntensity = 0.4\n[StarFeedback]\nMode = AudioOnly\nSoundVolume = 0.7\n[EventStrength]\nStarMilestone1 = 1.5\n");
        var gains=new HapticConfig(new ConfigFile(gainPath,false));
        bool gainCorrect=Math.Abs(gains.Intensity-.4f)<.0001 && Math.Abs(gains.SoundVolume.Value-.7f)<.0001 &&
            !File.ReadAllText(gainPath).Contains("[EventStrength]");
        gainCorrect=gainCorrect && gains.PatternFor(GameEventType.StarMilestone1,StarFeedbackMode.HapticsOnly).TotalDurationMs==55 &&
            Math.Abs(gains.PatternFor(GameEventType.StarMilestone1,StarFeedbackMode.HapticsOnly).SegmentAt(0).Right-.32f)<.0001 &&
            gains.FeedbackMode==StarFeedbackMode.AudioOnly && !gains.HapticsEnabled.Value && gains.AudioEnabled.Value;
        if(!gainCorrect){failed++;Console.WriteLine("FAIL retired gains reset while master volume and mode migrate");}
        else Console.WriteLine("PASS retired gains reset while master volume and mode migrate");
        string invalidPath=Path.Combine(root,"gain-infinity.cfg");
        File.WriteAllText(invalidPath,"[EventStrength]\nThrowSuccess = Infinity\n");
        var clamped=new HapticConfig(new ConfigFile(invalidPath,false));
        bool clampCorrect=!File.ReadAllText(invalidPath).Contains("[EventStrength]") &&
            clamped.PatternFor(GameEventType.ThrowSuccess).SegmentAt(0).Right==.33f;
        if(!clampCorrect){failed++;Console.WriteLine("FAIL retired nonfinite gain cannot affect output");}
        else Console.WriteLine("PASS retired nonfinite gain cannot affect output");
        string musicPath=Path.Combine(root,"v14-preserve.cfg");
        File.WriteAllText(musicPath,"[General]\nMasterIntensity = 0.4\n[StarFeedback]\nSoundPackId = future-pack\nSoundVolume = 0.7006757\nMaxSoundDurationMs = 700\n[Patterns]\nStarMilestone1 = 0.05,0.22,75\nStarMilestone2 = 0.9,0.1,123\nStarMilestone1HapticsOnly = 0.05,0.22,75;0,0,45;0.03,0.13,25\n");
        var music=new HapticConfig(new ConfigFile(musicPath,false));
        bool musicCorrect=music.SoundPackId.Value=="future-pack" && Math.Abs(music.SoundVolume.Value-.7006757f)<.000001 && music.Intensity==.4f && !File.ReadAllText(musicPath).Contains("MaxSoundDurationMs =") &&
            music.PatternFor(GameEventType.StarMilestone1).TotalDurationMs==55 && music.PatternFor(GameEventType.StarMilestone2).TotalDurationMs==123 &&
            music.PatternFor(GameEventType.StarMilestone1,StarFeedbackMode.HapticsOnly).TotalDurationMs==55 && gains.SoundPackId.Value==RewardSoundPack.DefaultId;
        if(!musicCorrect){failed++;Console.WriteLine("FAIL v14 defaults migrate while custom profiles and pack preference survive");}
        else Console.WriteLine("PASS v14 defaults migrate while custom profiles and pack preference survive");
        string precisionPath=Path.Combine(root,"v14-custom-precision.cfg");
        const string precise="0.0504,0.2204,75",preciseTail="0.0504,0.2204,75;0,0,45;0.0304,0.1304,25";
        File.WriteAllText(precisionPath,"[Patterns]\nStarMilestone1 = "+precise+"\nStarMilestone1HapticsOnly = "+preciseTail+"\n");
        var precision=new HapticConfig(new ConfigFile(precisionPath,false));
        bool precisionCorrect=precision.Patterns[GameEventType.StarMilestone1].Value==precise && precision.OneStarTail.Value==preciseTail &&
            precision.PatternFor(GameEventType.StarMilestone1).TotalDurationMs==75 &&
            precision.PatternFor(GameEventType.StarMilestone1,StarFeedbackMode.HapticsOnly).TotalDurationMs==145;
        if(!precisionCorrect){failed++;Console.WriteLine("FAIL v14 migration preserves submilliscale custom motor values");}
        else Console.WriteLine("PASS v14 migration preserves submilliscale custom motor values");
        bool retiredCorrect=true;
        foreach(string id in new[]{"joyful-cartoon-jazz","crisp-reward","JOYFUL-CARTOON-JAZZ"})
        {
            string path=Path.Combine(root,"retired-"+id+".cfg");File.WriteAllText(path,"[StarFeedback]\nSoundPackId = "+id+"\nSoundVolume = 0.42\n");
            var retired=new HapticConfig(new ConfigFile(path,false));
            retiredCorrect=retiredCorrect && retired.SoundPackId.Value=="turbo_swing" && retired.SoundVolume.Value==.42f;
        }
        string defaultPath=Path.Combine(root,"new-audio-default.cfg");File.WriteAllText(defaultPath,"");
        var defaults=new HapticConfig(new ConfigFile(defaultPath,false));
        retiredCorrect=retiredCorrect && defaults.SoundPackId.Value=="turbo_swing" && defaults.SoundVolume.Value==1;
        if(!retiredCorrect){failed++;Console.WriteLine("FAIL retired selections migrate and relative gameSFX gain defaults100percent");}
        else Console.WriteLine("PASS retired selections migrate and relative gameSFX gain defaults100percent");
        bool channelsCorrect=defaults.HapticsEnabled.Value && defaults.AudioEnabled.Value;
        foreach(string mode in new[]{"HapticsAndAudio","HapticsOnly","AudioOnly","Disabled","BadMode"})
        {
            string path=Path.Combine(root,"channels-"+mode+".cfg");
            File.WriteAllText(path,"[General]\nEnabled = true\n[StarFeedback]\nMode = "+mode+"\n");
            var migrated=new HapticConfig(new ConfigFile(path,false));
            // Invalid enum text is rejected by BepInEx and falls back to the legacy default.
            bool h=mode=="HapticsAndAudio" || mode=="HapticsOnly" || mode=="BadMode";
            bool a=mode=="HapticsAndAudio" || mode=="AudioOnly" || mode=="BadMode";
            channelsCorrect=channelsCorrect && migrated.HapticsEnabled.Value==h && migrated.AudioEnabled.Value==a &&
                !HasSetting(path,"StarFeedback","Mode") && !HasSetting(path,"General","Enabled");
        }
        string offPath=Path.Combine(root,"channels-off.cfg");
        File.WriteAllText(offPath,"[General]\nEnabled = false\n[StarFeedback]\nMode = HapticsAndAudio\n");
        var off=new HapticConfig(new ConfigFile(offPath,false));channelsCorrect=channelsCorrect && !off.AnyOutputEnabled;
        if(!channelsCorrect){failed++;Console.WriteLine("FAIL legacy modes migrate to independent master channels");}
        else Console.WriteLine("PASS legacy modes migrate to independent master channels");
        string explicitPath=Path.Combine(root,"channels-explicit.cfg");
        File.WriteAllText(explicitPath,"[General]\nEnabled = false\nHapticsEnabled = false\nAudioEnabled = true\nMasterIntensity = 0.42\n[Combo]\nEnabled = false\n[Stars]\nEnabled = false\n[StarFeedback]\nMode = Disabled\nSoundVolume = 0.37\nSoundPackId = kitchen_rock\n");
        var explicitChannels=new HapticConfig(new ConfigFile(explicitPath,false));
        bool explicitCorrect=!explicitChannels.HapticsEnabled.Value && explicitChannels.AudioEnabled.Value && explicitChannels.FeedbackMode==StarFeedbackMode.AudioOnly;
        explicitChannels.ToggleAllOutput();explicitCorrect=explicitCorrect && !explicitChannels.AnyOutputEnabled;
        explicitChannels.ToggleAllOutput();explicitCorrect=explicitCorrect && explicitChannels.HapticsEnabled.Value && explicitChannels.AudioEnabled.Value &&
            explicitChannels.Intensity==.42f && explicitChannels.SoundVolume.Value==.37f && explicitChannels.SoundPackId.Value=="kitchen_rock";
        var reloaded=new HapticConfig(new ConfigFile(explicitPath,false));
        explicitCorrect=explicitCorrect && reloaded.HapticsEnabled.Value && reloaded.AudioEnabled.Value &&
            !HasSetting(explicitPath,"General","Enabled");
        if(!explicitCorrect){failed++;Console.WriteLine("FAIL explicit channel precedence F10 and persistence");}
        else Console.WriteLine("PASS explicit channel precedence F10 and persistence");
        const string oldThree="0,0.3,55;0,0,50;0,0.35,60;0,0,50;0.22,0.43,80";
        const string oldFour="0,0.31,55;0,0,40;0,0.35,55;0,0,40;0,0.39,55;0,0,40;0.25,0.48,95";
        string v16Path=Path.Combine(root,"v16-upgrade.cfg");
        File.WriteAllText(v16Path,"[General]\nMasterIntensity = 0.42\n[StarFeedback]\nSoundVolume = 0.37\nSoundPackId = future-pack\n[Combo]\nTriggerMode = EveryOrderedDelivery\n[Patterns]\nComboLevel3 = "+oldThree+"\nComboLevel4 = "+oldFour+"\nOrderExpired = 0.4,0.3,250\n");
        var v16=new HapticConfig(new ConfigFile(v16Path,false));
        bool v16Correct=v16.ComboMode==ComboTriggerMode.OnLevelUp && !v16.IsEventEnabled(GameEventType.ThrowSuccess) &&
            !v16.IsEventEnabled(GameEventType.CatchSuccess) && !v16.IsEventEnabled(GameEventType.FoodBurned) &&
            v16.PatternFor(GameEventType.DeliveryOrdered).TotalDurationMs==90 && v16.PatternFor(GameEventType.DeliveryFailure).TotalDurationMs==430 &&
            v16.PatternFor(GameEventType.OrderExpired).TotalDurationMs==505 && v16.PatternFor(GameEventType.ComboLevel3).TotalDurationMs==375 &&
            v16.PatternFor(GameEventType.ComboLevel4).TotalDurationMs==490 && v16.PatternFor(GameEventType.FireStart).TotalDurationMs==820 &&
            v16.Intensity==.42f && v16.SoundVolume.Value==.37f && v16.SoundPackId.Value=="future-pack" && v16.PatternFor(GameEventType.TestPulse).TotalDurationMs==80;
        if(!v16Correct){failed++;Console.WriteLine("FAIL v16 defaults known profiles and Combo A migrate without resetting global preferences");}
        else Console.WriteLine("PASS v16 defaults known profiles and Combo A migrate without resetting global preferences");
        string customPath=Path.Combine(root,"v16-custom.cfg");
        const string customThree="0.0004,0.3,55;0,0,50;0,0.35,60;0,0,50;0.22,0.43,80";
        File.WriteAllText(customPath,"[Patterns]\nComboLevel3 = "+customThree+"\nComboLevel4 = "+oldFour+"\nDeliveryFailure = invalid\nOrderExpired = 0.5,0,505\n");
        var custom=new HapticConfig(new ConfigFile(customPath,false));
        bool customCorrect=custom.Patterns[GameEventType.ComboLevel3].Value==customThree && custom.PatternFor(GameEventType.ComboLevel3).SegmentAt(0).Left==.0004f &&
            custom.PatternFor(GameEventType.ComboLevel4).SegmentAt(6).Right==.79f && custom.Patterns[GameEventType.DeliveryFailure].Value=="invalid" &&
            custom.PatternFor(GameEventType.DeliveryFailure)==null && custom.PatternFor(GameEventType.OrderExpired)==null;
        // Single segments remain capped at500ms even for extended negative patterns.
        if(!customCorrect){failed++;Console.WriteLine("FAIL v16 exact custom and invalid patterns preserved independently");}
        else Console.WriteLine("PASS v16 exact custom and invalid patterns preserved independently");
        string featuresPath=Path.Combine(root,"feature-switches.cfg");
        File.WriteAllText(featuresPath,"[Stars]\nEnabled = false\nHapticsEnabled = true\n[Hazards]\nHapticsEnabled = false\n[Events]\nFireReminder = false\n");
        var features=new HapticConfig(new ConfigFile(featuresPath,false));
        bool migratedFeatures=features.StarHapticsEnabled.Value && !features.StarAudioEnabled.Value && !features.HazardHapticsEnabled.Value &&
            !HasSetting(featuresPath,"Stars","Enabled") && features.StarMode==StarFeedbackMode.HapticsOnly;
        var oldStars=new HapticConfig(new ConfigFile(explicitPath,false));
        migratedFeatures=migratedFeatures && !oldStars.StarHapticsEnabled.Value && !oldStars.StarAudioEnabled.Value;
        if(!migratedFeatures){failed++;Console.WriteLine("FAIL legacy star switch migrates with explicit channel precedence");}
        else Console.WriteLine("PASS legacy star switch migrates with explicit channel precedence");
        bool modes=true;
        for(int bits=0;bits<16;bits++)
        {
            features.HapticsEnabled.Value=(bits&1)!=0;features.AudioEnabled.Value=(bits&2)!=0;
            features.StarHapticsEnabled.Value=(bits&4)!=0;features.StarAudioEnabled.Value=(bits&8)!=0;
            bool h=(bits&5)==5,a=(bits&10)==10;
            StarFeedbackMode mode=h?(a?StarFeedbackMode.HapticsAndAudio:StarFeedbackMode.HapticsOnly):(a?StarFeedbackMode.AudioOnly:StarFeedbackMode.Disabled);
            modes=modes && features.StarMode==mode && features.IsEventEnabled(GameEventType.StarMilestone1)==h && features.IsEventEnabled(GameEventType.StarMilestone3)==(h||a);
        }
        features.StarHapticsEnabled.Value=false;features.StarAudioEnabled.Value=true;
        features.ToggleAllOutput();features.ToggleAllOutput();
        var savedFeatures=new HapticConfig(new ConfigFile(featuresPath,false));
        modes=modes && !savedFeatures.StarHapticsEnabled.Value && savedFeatures.StarAudioEnabled.Value && !savedFeatures.HazardHapticsEnabled.Value;
        var tracker=new StarMilestoneTracker();ScoreThresholds limits;ScoreThresholds.TryCreate(new[]{10,20,30},out limits);
        tracker.Prime(new ScoreSnapshot("feature-round",0,0,limits,true,0));
        features.StarHapticsEnabled.Value=false;features.StarAudioEnabled.Value=false;
        int milestone=tracker.Observe(new ScoreSnapshot("feature-round",0,10,limits,true,10),features.IsEventEnabled(GameEventType.StarMilestone1));
        modes=modes && CelebrationCoordinator.Select(GameEventType.DeliveryOrdered,milestone)==GameEventType.DeliveryOrdered;
        features.StarAudioEnabled.Value=true;
        modes=modes && tracker.Observe(new ScoreSnapshot("feature-round",0,10,limits,true,20),features.IsEventEnabled(GameEventType.StarMilestone1))==0;
        if(!modes){failed++;Console.WriteLine("FAIL feature modes masters F10 persistence and disabled milestone fallback");}
        else Console.WriteLine("PASS feature modes masters F10 persistence and disabled milestone fallback");
        features.HazardHapticsEnabled.Value=false;
        bool hazardsOff=true;foreach(var type in new[]{GameEventType.BurnWarning,GameEventType.FoodBurned,GameEventType.FireStart,GameEventType.FireReminder})
            hazardsOff=hazardsOff && !features.IsEventEnabled(type);
        hazardsOff=hazardsOff && features.IsEventEnabled(GameEventType.DeliveryFailure) && features.IsEventEnabled(GameEventType.OrderExpired) &&
            features.ShouldDispatch(GameEventType.FireStart) && !features.ShouldDispatch(GameEventType.FoodBurned);
        features.HazardHapticsEnabled.Value=true;
        hazardsOff=hazardsOff && features.IsEventEnabled(GameEventType.FireStart) && !features.IsEventEnabled(GameEventType.FireReminder) && !features.IsEventEnabled(GameEventType.FoodBurned);
        if(!hazardsOff){failed++;Console.WriteLine("FAIL hazard group preserves individual switches and negative deliveries");}
        else Console.WriteLine("PASS hazard group preserves individual switches and negative deliveries");
        string star17Path=Path.Combine(root,"v17-stars.cfg");
        File.WriteAllText(star17Path,"[General]\nMasterIntensity = 0.42\n[StarFeedback]\nSoundVolume = 0.37\nSoundPackId = future-pack\n[Patterns]\nStarMilestone1 = 0.1,0.22,55;0,0,90;0.05,0.17,35\nStarMilestone2 = 0.14,0.23,70;0,0,105;0.17,0.35,110\nStarMilestone3 = 0.18,0.26,55;0,0,70;0.23,0.34,80;0,0,75;0.32,0.43,145\nStarMilestone4 = 0.2,0.28,70;0,0,75;0.24,0.34,75;0,0,75;0.31,0.43,85;0,0,90;0.43,0.51,190\nStarMilestone1HapticsOnly = 0.1,0.22,55;0,0,90;0.05,0.17,35\n");
        var migrationLog=new System.Collections.Generic.List<string>();
        var star17=new HapticConfig(new ConfigFile(star17Path,false),migrationLog.Add);
        bool star17Correct=star17.PatternFor(GameEventType.StarMilestone1).TotalDurationMs==55 && star17.PatternFor(GameEventType.StarMilestone2).TotalDurationMs==145 &&
            star17.PatternFor(GameEventType.StarMilestone3).TotalDurationMs==250 && star17.PatternFor(GameEventType.StarMilestone4).TotalDurationMs==630 &&
            star17.PatternFor(GameEventType.StarMilestone1,StarFeedbackMode.HapticsOnly).TotalDurationMs==55 && star17.Intensity==.42f && star17.SoundVolume.Value==.37f &&
            star17.Star3Volume.Value==1 && star17.Star4Volume.Value==1 && star17.Star4Selection.Value==RewardSoundPack.CustomStarId && star17.SoundPackId.Value=="future-pack" && migrationLog.Count==5;
        if(!star17Correct){failed++;Console.WriteLine("FAIL v17 known star defaults migrate while preferences and full gain survive");}
        else Console.WriteLine("PASS v17 known star defaults migrate while preferences and full gain survive");
        star17.StarHapticsEnabled.Value=false;star17.StarAudioEnabled.Value=true;
        bool levelModes=!star17.IsEventEnabled(GameEventType.StarMilestone1) && !star17.IsEventEnabled(GameEventType.StarMilestone2) &&
            star17.IsEventEnabled(GameEventType.StarMilestone3) && star17.StarModeFor(GameEventType.StarMilestone1)==StarFeedbackMode.Disabled &&
            star17.StarModeFor(GameEventType.StarMilestone3)==StarFeedbackMode.AudioOnly;
        star17.Star3AudioFile.Value="custom/short.wav";star17.Star4AudioFile.Value="custom/long.wav";star17.Star4Selection.Value="kitchen_rock";star17.Star3Volume.Value=.8f;
        var star17Saved=new HapticConfig(new ConfigFile(star17Path,false));
        levelModes=levelModes && star17Saved.Star3AudioFile.Value=="custom/short.wav" && star17Saved.Star4AudioFile.Value=="custom/long.wav" &&
            star17Saved.Star4Selection.Value=="kitchen_rock" && Math.Abs(star17Saved.VolumeFor(GameEventType.StarMilestone3)-.296f)<.00001f &&
            star17Saved.VolumeFor(GameEventType.StarMilestone1)==0 && star17Saved.VolumeFor(GameEventType.StarMilestone4)==.37f;
        if(!levelModes){failed++;Console.WriteLine("FAIL v17 per-level channel policy independent audio paths and volume persist");}
        else Console.WriteLine("PASS v17 per-level channel policy independent audio paths and volume persist");
        string warningPath=Path.Combine(root,"order-warning-preserve.cfg");
        File.WriteAllText(warningPath,"[General]\nMasterIntensity = 0.42\n[Hazards]\nHapticsEnabled = false\n[StarFeedback]\nStar4Selection = kitchen_rock\nSoundVolume = 0.37\n");
        var warning=new HapticConfig(new ConfigFile(warningPath,false));
        bool warningCorrect=!warning.IsEventEnabled(GameEventType.OrderWarning) && !warning.ShouldDispatch(GameEventType.OrderWarning) &&
            warning.ShouldDispatch(GameEventType.FireStart) && warning.PatternFor(GameEventType.OrderWarning).TotalDurationMs==240 &&
            warning.Intensity==.42f && warning.SoundVolume.Value==.37f && warning.Star4Selection.Value=="kitchen_rock";
        warning.HazardHapticsEnabled.Value=true;
        var warningSaved=new HapticConfig(new ConfigFile(warningPath,false));
        warningCorrect=warningCorrect && warningSaved.IsEventEnabled(GameEventType.OrderWarning) && warningSaved.ShouldDispatch(GameEventType.OrderWarning) &&
            warningSaved.HazardHapticsEnabled.Value && warningSaved.Star4Selection.Value=="kitchen_rock";
        if(!warningCorrect){failed++;Console.WriteLine("FAIL order warning shares existing persisted hazard switch without muting fire music priority");}
        else Console.WriteLine("PASS order warning shares existing persisted hazard switch without muting fire music priority");
        if(!PairedBinding(root)){failed++;Console.WriteLine("FAIL binding menu publishes only a complete saved pair and preserves preferences");}
        else Console.WriteLine("PASS binding menu publishes only a complete saved pair and preserves preferences");
        if(!BindingWriteFailure(root)){failed++;Console.WriteLine("FAIL binding locked-file save restores memory without notification");}
        else Console.WriteLine("PASS binding locked-file save restores memory without notification");
        if(!InvalidBinding(root)){failed++;Console.WriteLine("FAIL binding partial and out-of-range commits do not alter saved configuration");}
        else Console.WriteLine("PASS binding partial and out-of-range commits do not alter saved configuration");
        if(!RoundExtrasConfig(root)){failed++;Console.WriteLine("FAIL round extras profile changes preserve config and independent audio");}
        else Console.WriteLine("PASS round extras profile changes preserve config and independent audio");
        if(!SharedDeliveryConfig(root)){failed++;Console.WriteLine("FAIL shared delivery explicit switch ignores retired key and preserves audio preferences");}
        else Console.WriteLine("PASS shared delivery explicit switch ignores retired key and preserves audio preferences");
        Console.WriteLine("RESULT " + (content.Length+22 - failed) + "/" + (content.Length+22) + " config migration passed");
        return failed == 0 ? 0 : 1;
    }
    private static bool SharedDeliveryConfig(string root)
    {
        string path=Path.Combine(root,"shared-delivery.cfg");
        File.WriteAllText(path,"[Routing]\nAllowTeamDeliveryFallback = true\n[General]\nMasterIntensity = 0.4\n[StarFeedback]\nSoundVolume = 0.6\n[Haptics]\nPreset = Light\n");
        var c=new HapticConfig(new ConfigFile(path,false));bool ok=!c.ShareTeamDeliveries.Value;
        c.ShareTeamDeliveries.Value=true;var loaded=new HapticConfig(new ConfigFile(path,false));
        ok=ok && loaded.ShareTeamDeliveries.Value && loaded.Preset.Value==HapticPreset.Light && loaded.StarAudioEnabled.Value && loaded.AudioEnabled.Value &&
            Math.Abs(loaded.Intensity-.4f)<.0001 && Math.Abs(loaded.SoundVolume.Value-.6f)<.0001;
        loaded.ShareTeamDeliveries.Value=false;return ok && !new HapticConfig(new ConfigFile(path,false)).ShareTeamDeliveries.Value;
    }
    private static bool RoundExtrasConfig(string root)
    {
        string path=Path.Combine(root,"round-extras.cfg");const string custom="0.2,0.4,100;0,0,80;0.1,0.3,60";
        File.WriteAllText(path,"[General]\nMasterIntensity = 0.45\n[Patterns]\nCatchSuccess = "+custom+"\n[Stars]\nAudioEnabled = false\n[StarFeedback]\nSoundVolume = 0.7\n");
        var c=new HapticConfig(new ConfigFile(path,false));
        bool ok=!c.RoundCuesEnabled.Value && !c.DirectionalEnabled.Value && c.Preset.Value==HapticPreset.Standard &&
            !c.IsEventEnabled(GameEventType.RoundCountdown) && !c.IsEventEnabled(GameEventType.RoundCompleted);
        c.RoundCuesEnabled.Value=true;c.Preset.Value=HapticPreset.Light;
        ok=ok && c.PatternFor(GameEventType.CatchSuccess).TotalDurationMs==180 && c.Patterns[GameEventType.CatchSuccess].Value==custom;
        c.Preset.Value=HapticPreset.RemindersOnly;
        ok=ok && c.PatternFor(GameEventType.CatchSuccess)==null && c.PatternFor(GameEventType.StarMilestone4)==null &&
            c.PatternFor(GameEventType.RoundCountdown)!=null && c.PatternFor(GameEventType.RoundCompleted)==null && c.PatternFor(GameEventType.TestPulse).TotalDurationMs==80;
        c.Preset.Value=HapticPreset.Standard;
        ok=ok && c.PatternFor(GameEventType.CatchSuccess).TotalDurationMs==240 && c.IsEventEnabled(GameEventType.RoundCountdown) &&
            !c.StarAudioEnabled.Value && c.AudioEnabled.Value && Math.Abs(c.SoundVolume.Value-.7f)<.0001 && Math.Abs(c.Intensity-.45f)<.0001;
        var loaded=new HapticConfig(new ConfigFile(path,false));
        return ok && loaded.RoundCuesEnabled.Value && loaded.Patterns[GameEventType.CatchSuccess].Value==custom;
    }
    private static bool PairedBinding(string root)
    {
        string path=Path.Combine(root,"paired-binding.cfg");
        File.WriteAllText(path,"[Devices]\nLocalGamePadSlot = 0\nXInputIndex = 0\n[General]\nMasterIntensity = 0.42\n[StarFeedback]\nStar4Selection = kitchen_rock\nSoundVolume = 0.37\n");
        var file=new ConfigFile(path,false);var settings=new HapticConfig(file);int notifications=0;bool complete=true;
        EventHandler handler=delegate(object sender,EventArgs e){notifications++;complete=complete && sender==settings && settings.LocalPadSlot.Value==3 && settings.XInputIndex.Value==2;};
        settings.WatchOutputChanges(handler);
        bool result=settings.ApplyBinding(new ControllerBinding(3,2));settings.UnwatchOutputChanges(handler);
        var loaded=new HapticConfig(new ConfigFile(path,false));
        bool ok=result && notifications==1 && complete && loaded.LocalPadSlot.Value==3 && loaded.XInputIndex.Value==2 &&
            loaded.Intensity==.42f && loaded.SoundVolume.Value==.37f && loaded.Star4Selection.Value=="kitchen_rock";
        settings.ApplyBinding(new ControllerBinding(-1,-1));
        loaded=new HapticConfig(new ConfigFile(path,false));
        ok=ok && notifications==1 && loaded.LocalPadSlot.Value==-1 && loaded.XInputIndex.Value==-1;
        int external=0;object externalSender=null;EventHandler individual=(sender,e)=>{external++;externalSender=sender;};
        settings.WatchOutputChanges(individual);settings.XInputIndex.Value=1;settings.UnwatchOutputChanges(individual);
        return ok && external==1 && externalSender==settings.XInputIndex;
    }
    private static bool BindingWriteFailure(string root)
    {
        string path=Path.Combine(root,"binding-locked.cfg");File.WriteAllText(path,"[Devices]\nLocalGamePadSlot = 0\nXInputIndex = 0\n");
        var file=new ConfigFile(path,false);var settings=new HapticConfig(file);int notifications=0;
        settings.WatchOutputChanges((sender,e)=>notifications++);string before=File.ReadAllText(path);bool threw=false,autoSave=file.SaveOnConfigSet;
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
        {try{settings.ApplyBinding(new ControllerBinding(2,1));}catch(IOException){threw=true;}}
        return threw && settings.LocalPadSlot.Value==0 && settings.XInputIndex.Value==0 && notifications==0 &&
            file.SaveOnConfigSet==autoSave && File.ReadAllText(path)==before;
    }
    private static bool InvalidBinding(string root)
    {
        string path=Path.Combine(root,"binding-invalid.cfg");var settings=new HapticConfig(new ConfigFile(path,false));
        string before=File.ReadAllText(path);int rejected=0;
        foreach(var binding in new[]{new ControllerBinding(-1,0),new ControllerBinding(0,-1),new ControllerBinding(15,0),new ControllerBinding(0,4),new ControllerBinding(-2,-1)})
            try{settings.ApplyBinding(binding);}catch(ArgumentException){rejected++;}
        return rejected==5 && settings.LocalPadSlot.Value==-1 && settings.XInputIndex.Value==-1 && File.ReadAllText(path)==before;
    }
    private static bool HasSetting(string path,string section,string key)
    {
        string current="";foreach(string line in File.ReadAllLines(path))
        {string text=line.Trim();if(text.StartsWith("[") && text.EndsWith("]"))current=text.Substring(1,text.Length-2);
            else if(current==section && text.StartsWith(key+" ="))return true;}
        return false;
    }
}
