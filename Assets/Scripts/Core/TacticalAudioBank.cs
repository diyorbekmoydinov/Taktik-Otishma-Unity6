using UnityEngine;

/// <summary>
/// Zero-GC protsedural harbiy ovoz banki:
/// - M16A3 / AK-74M o'q ovozi
/// - 3 bosqichli qayta o'qlash (MagOut, MagIn, BoltRack)
/// - 3 xil qadam tovushi (Yurish / Yugurish)
/// - Sakrash va yerga tushish ovozlari
/// </summary>
public static class TacticalAudioBank
{
    private const int SampleRate = 22050;

    private static AudioClip rifleShotClip;
    private static AudioClip reloadMagOutClip;
    private static AudioClip reloadMagInClip;
    private static AudioClip reloadBoltRackClip;
    private static AudioClip[] footstepClips;
    private static AudioClip jumpTakeoffClip;
    private static AudioClip landImpactClip;
    private static AudioClip hitBodyClip;
    private static AudioClip hitHeadClip;
    private static AudioClip hurtClip;
    private static AudioClip realShotClip;
    private static AudioClip realAcrSilencedClip;
    private static AudioClip realSaigaShotgunClip;
    private static AudioClip realAk74mShotClip;
    private static AudioClip realSmgShotClip;
    private static AudioClip realPistolShotClip;
    private static AudioClip realDmrShotClip;
    private static AudioClip realSniperShotClip;
    private static AudioClip realAcrMagOut;
    private static AudioClip realAcrMagIn;
    private static AudioClip realAcrBolt;
    private static AudioClip realSaigaMagOut;
    private static AudioClip realSaigaMagIn;
    private static AudioClip realSaigaBolt;
    private static AudioClip realM4MagOut;
    private static AudioClip realM4MagIn;
    private static AudioClip realM4Bolt;
    private static AudioClip realReloadClip;
    private static AudioClip realFootstepClip;
    private static AudioClip realKnifeStabClip;
    private static AudioClip realMetroAmbientClip;
    private static AudioClip realFlashlightClickClip;
    private static AudioClip realTerminalHackClip;
    private static AudioClip realLaserGateDownClip;
    private static AudioClip realSupplyPickupClip;
    private static AudioClip knifeStabFallbackClip;
    private static AudioClip doorOpenClip;
    private static AudioClip doorCloseClip;
    private static AudioClip[] realSoldierDeathClips;
    private static AudioClip realSoldierHitPainClip;
    private static AudioClip[] realZombieRoarClips;
    private static AudioClip[] realZombieHitClips;
    private static AudioClip[] realZombieDeathClips;
    private static AudioClip soldierDeathFallbackClip;
    private static AudioClip bodyFallClip;
    private static AudioClip glassCrackClip;
    private static AudioClip glassShatterClip;
    private static AudioClip monsterRoarClip;
    private static AudioClip monsterHitClip;
    private static AudioClip monsterDeathClip;
    private static AudioClip carStartClip;
    private static AudioClip carEngineLoopClip;
    private static AudioClip carBrakeScreechClip;
    private static AudioClip carBlinkerClickClip;
    private static AudioClip truckStartClip;
    private static AudioClip truckEngineLoopClip;
    private static AudioClip truckBrakeAirClip;
    private static AudioClip heliLoopClip;
    private static AudioClip heliCannonClip;
    private static AudioClip rocketLaunchClip;
    private static AudioClip rocketExplodeClip;
    private static AudioClip missileWarnClip;
    private static AudioClip cityAmbientClip;
    private static AudioClip[] zoneTransitionClips;
    private static AudioClip[] guardChatterClips;
    private static AudioClip realRocketLaunchClip;
    private static AudioClip realRocketExplodeClip;
    private static AudioClip realHeliCannonClip;
    private static AudioClip realMissileWarnClip;
    private static AudioClip realHeliLoopClip;
    private static AudioClip realDoorOpenClip;
    private static AudioClip realDoorCloseClip;
    private static AudioClip realTruckEngineClip;
    private static AudioClip realCarEngineClip;
    private static AudioClip realCityAmbientClip;
    private static AudioClip realBodyFallClip;
    private static AudioClip realLandImpactClip;
    private static AudioClip realGlassImpactClip;
    private static AudioClip realGlassShatterClip;
    private static AudioClip realDroneHoverClip;
    private static AudioClip werewolfHowlClip;
    private static AudioClip arachnidChitterClip;
    private static AudioClip acidSpitClip;
    private static AudioClip acidSplashClip;
    private static AudioClip titanRoarClip;
    private static AudioClip groundSlamClip;
    private static AudioClip mechStepClip;
    private static AudioClip bulletWhizClip;
    private static bool realAssetsChecked;
    private static bool combatPrewarmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        rifleShotClip = null;
        reloadMagOutClip = null;
        reloadMagInClip = null;
        reloadBoltRackClip = null;
        footstepClips = null;
        jumpTakeoffClip = null;
        landImpactClip = null;
        hitBodyClip = null;
        hitHeadClip = null;
        hurtClip = null;
        realShotClip = null;
        realAcrSilencedClip = null;
        realSaigaShotgunClip = null;
        realAk74mShotClip = null;
        realSmgShotClip = null;
        realPistolShotClip = null;
        realDmrShotClip = null;
        realSniperShotClip = null;
        realAcrMagOut = null;
        realAcrMagIn = null;
        realAcrBolt = null;
        realSaigaMagOut = null;
        realSaigaMagIn = null;
        realSaigaBolt = null;
        realM4MagOut = null;
        realM4MagIn = null;
        realM4Bolt = null;
        realReloadClip = null;
        realFootstepClip = null;
        realKnifeStabClip = null;
        realMetroAmbientClip = null;
        realFlashlightClickClip = null;
        realTerminalHackClip = null;
        realLaserGateDownClip = null;
        realSupplyPickupClip = null;
        knifeStabFallbackClip = null;
        doorOpenClip = null;
        doorCloseClip = null;
        realSoldierDeathClips = null;
        realSoldierHitPainClip = null;
        realZombieRoarClips = null;
        realZombieHitClips = null;
        realZombieDeathClips = null;
        soldierDeathFallbackClip = null;
        bodyFallClip = null;
        glassCrackClip = null;
        glassShatterClip = null;
        monsterRoarClip = null;
        monsterHitClip = null;
        monsterDeathClip = null;
        carStartClip = null;
        carEngineLoopClip = null;
        carBrakeScreechClip = null;
        carBlinkerClickClip = null;
        truckStartClip = null;
        truckEngineLoopClip = null;
        truckBrakeAirClip = null;
        heliLoopClip = null;
        heliCannonClip = null;
        rocketLaunchClip = null;
        rocketExplodeClip = null;
        missileWarnClip = null;
        cityAmbientClip = null;
        zoneTransitionClips = null;
        guardChatterClips = null;
        realRocketLaunchClip = null;
        realRocketExplodeClip = null;
        realHeliCannonClip = null;
        realMissileWarnClip = null;
        realHeliLoopClip = null;
        realDoorOpenClip = null;
        realDoorCloseClip = null;
        realTruckEngineClip = null;
        realCarEngineClip = null;
        realCityAmbientClip = null;
        realBodyFallClip = null;
        realLandImpactClip = null;
        realGlassImpactClip = null;
        realGlassShatterClip = null;
        realDroneHoverClip = null;
        werewolfHowlClip = null;
        arachnidChitterClip = null;
        acidSpitClip = null;
        acidSplashClip = null;
        titanRoarClip = null;
        groundSlamClip = null;
        mechStepClip = null;
        bulletWhizClip = null;
        monsterRoarIdx = 0;
        monsterHitIdx = 0;
        monsterDeathIdx = 0;
        zombieRealMixedRoars = null;
        zombieRealMixedHit = null;
        zombieRealMixedDeath = null;
        realAssetsChecked = false;
        combatPrewarmed = false;
    }

    public static void PrewarmCombatClips()
    {
        if (combatPrewarmed) return;
        combatPrewarmed = true;

        EnsureRealClipsLoaded();
        GetRifleShotClip();
        GetHitmarkerClip(false);
        GetHitmarkerClip(true);
        GetHurtClip();
        GetSoldierHitPainClip();
        GetSoldierDeathClip(0);
        GetBodyFallClip();
        GetKnifeStabClip();
        GetReloadMagOutClip(WeaponId.M16A3);
        GetReloadMagInClip(WeaponId.M16A3);
        GetReloadBoltRackClip(WeaponId.M16A3);
        GetMonsterRoarClip();
        GetMonsterHitClip();
        GetMonsterDeathClip();
        for (int i = 0; i < 4; i++)
        {
            GetFootstepClip(i);
        }
    }

    private static void EnsureRealClipsLoaded()
    {
        if (realAssetsChecked) return;
        realAssetsChecked = true;

        AudioClip rawFire = Resources.Load<AudioClip>("Audio/M4_Fire");
        if (rawFire != null)
        {
            if (rawFire.loadState != AudioDataLoadState.Loaded) rawFire.LoadAudioData();
            realShotClip = rawFire.length > 0.45f
                ? SliceTrimmedShot(rawFire, 0.12f, 0.26f, "Real_M4_SingleShot")
                : rawFire;
        }

        AudioClip rawAcr = Resources.Load<AudioClip>("Audio/ACR_Silenced_Fire");
        if (rawAcr != null)
        {
            if (rawAcr.loadState != AudioDataLoadState.Loaded) rawAcr.LoadAudioData();
            realAcrSilencedClip = SliceTrimmedShot(rawAcr, 0.06f, 0.34f, "Real_ACR_Silenced");
        }

        AudioClip rawSaiga = Resources.Load<AudioClip>("Audio/Saiga_Shotgun_Fire");
        if (rawSaiga != null)
        {
            if (rawSaiga.loadState != AudioDataLoadState.Loaded) rawSaiga.LoadAudioData();
            realSaigaShotgunClip = SliceTrimmedShot(rawSaiga, 0.06f, 1.15f, "Real_Saiga_Shotgun");
        }

        // Har bir qurolning o'ziga xos haqiqiy o'q ovozi (real PCM asosida, sintetik chiyillashsiz, Zero-GC):
        if (realShotClip != null)
        {
            // AK-74M o'zining asl haqiqiy o'q ovozini (realShotClip + WeaponCatalog 0.86..0.95 pitch) saqlab qoladi:
            realAk74mShotClip = realShotClip;
            realSmgShotClip = BuildShapedWeaponShot(realShotClip, 1.24f, 0.08f, 0f, 0.042f, 0.10f, 0.22f, 1.08f, "Real_SMG_Shot");
            realPistolShotClip = BuildShapedWeaponShot(realShotClip, 1.32f, 0.10f, 0f, 0.048f, 0.12f, 0.25f, 1.12f, "Real_Pistol_Shot");
            realDmrShotClip = BuildShapedWeaponShot(realShotClip, 0.92f, 0.20f, 0f, 0.068f, 0.16f, 0.42f, 1.16f, "Real_M4DMR_Shot");
        }
        AudioClip sniperBase = realSaigaShotgunClip != null ? realSaigaShotgunClip : realShotClip;
        if (sniperBase != null)
        {
            realSniperShotClip = BuildShapedWeaponShot(sniperBase, 0.78f, 0.34f, 0f, 0.105f, 0.26f, 0.84f, 1.28f, "Real_Sniper_338_Shot");
        }

        realAcrMagOut = LoadTrimmedClip("Audio/ACR_Reload_MagOut", 0.035f, 0.85f, "Real_ACR_MagOut");
        realAcrMagIn = LoadTrimmedClip("Audio/ACR_Reload_MagIn", 0.035f, 0.85f, "Real_ACR_MagIn");
        realAcrBolt = LoadTrimmedClip("Audio/ACR_Reload_Bolt", 0.035f, 1.10f, "Real_ACR_Bolt");

        realSaigaMagOut = LoadTrimmedClip("Audio/Saiga_Reload_MagOut", 0.035f, 0.85f, "Real_Saiga_MagOut");
        realSaigaMagIn = LoadTrimmedClip("Audio/Saiga_Reload_MagIn", 0.035f, 0.85f, "Real_Saiga_MagIn");
        realSaigaBolt = LoadTrimmedClip("Audio/Saiga_Reload_Bolt", 0.035f, 1.10f, "Real_Saiga_Bolt");

        realM4MagOut = LoadTrimmedClip("Audio/M4_Reload_MagOut", 0.035f, 0.85f, "Real_M4_MagOut");
        realM4MagIn = LoadTrimmedClip("Audio/M4_Reload_MagIn", 0.035f, 0.85f, "Real_M4_MagIn");
        realM4Bolt = LoadTrimmedClip("Audio/M4_Reload_Bolt", 0.035f, 1.10f, "Real_M4_Bolt");

        realReloadClip = LoadPreloadedClip("Audio/M4_Reload");
        realFootstepClip = LoadPreloadedClip("Audio/Footstep");
        realKnifeStabClip = LoadPreloadedClip("Audio/Knife_Stab");
        realMetroAmbientClip = LoadPreloadedClip("Audio/Metro_Ambient");
        realFlashlightClickClip = LoadTrimmedClip("Audio/Flashlight_Click", 0.03f, 0.45f, "Real_FlashlightClick");
        realTerminalHackClip = LoadTrimmedClip("Audio/Terminal_Hack", 0.03f, 0.90f, "Real_TerminalHack");
        realLaserGateDownClip = LoadTrimmedClip("Audio/LaserGate_Down", 0.03f, 1.80f, "Real_LaserGateDown");
        realSupplyPickupClip = LoadTrimmedClip("Audio/Supply_Pickup", 0.03f, 1.20f, "Real_SupplyPickup");

        // Haqiqiy askar o'lim va og'riq ovozlari — to'liq xom yozuv sifatida yuklanadi (kesilmasdan va yo'qolmasdan!):
        AudioClip d1 = LoadPreloadedClip("Audio/Soldier_Death_1");
        AudioClip d2 = LoadPreloadedClip("Audio/Soldier_Death_2");
        AudioClip d3 = LoadPreloadedClip("Audio/Soldier_Death_3");
        realSoldierDeathClips = new AudioClip[] { d1, d2, d3 };
        realSoldierHitPainClip = LoadPreloadedClip("Audio/Soldier_Hit_Pain");

        realZombieRoarClips = LoadNonNullClips("Audio/Zombie_Roar_1", "Audio/Zombie_Roar_2", "Audio/Zombie_Roar_3");
        realZombieHitClips = LoadNonNullClips("Audio/Zombie_Hit_1", "Audio/Zombie_Hit_2", "Audio/Zombie_Hit_3");
        realZombieDeathClips = LoadNonNullClips("Audio/Zombie_Death_1", "Audio/Zombie_Death_2");

        // 15 ta real yozib olingan harbiy va muhit SFX fayllari:
        realRocketLaunchClip = LoadPreloadedClip("Audio/Rocket_Launch");
        realRocketExplodeClip = LoadPreloadedClip("Audio/Rocket_Explode");
        realHeliCannonClip = LoadTrimmedClip("Audio/Heli_Cannon", 0.025f, 0.35f, "Real_HeliCannon");
        realMissileWarnClip = LoadPreloadedClip("Audio/Missile_Warn");
        realHeliLoopClip = LoadPreloadedClip("Audio/Helicopter_Loop");
        realDoorOpenClip = LoadPreloadedClip("Audio/Door_Open");
        realDoorCloseClip = LoadPreloadedClip("Audio/Door_Close");
        realTruckEngineClip = LoadPreloadedClip("Audio/Truck_Engine");
        realCarEngineClip = LoadPreloadedClip("Audio/Car_Engine");
        realCityAmbientClip = LoadPreloadedClip("Audio/City_Ambient");
        realBodyFallClip = LoadPreloadedClip("Audio/Body_Fall");
        realLandImpactClip = LoadPreloadedClip("Audio/Land_Impact");
        realGlassImpactClip = LoadPreloadedClip("Audio/Glass_Impact");
        realGlassShatterClip = LoadPreloadedClip("Audio/Glass_Shatter");
        realDroneHoverClip = LoadPreloadedClip("Audio/Drone_Hover");
    }

    public static AudioClip GetDroneHoverClip()
    {
        EnsureRealClipsLoaded();
        return realDroneHoverClip;
    }

    private static AudioClip[] LoadNonNullClips(params string[] paths)
    {
        System.Collections.Generic.List<AudioClip> list = new System.Collections.Generic.List<AudioClip>(paths.Length);
        for (int i = 0; i < paths.Length; i++)
        {
            AudioClip c = Resources.Load<AudioClip>(paths[i]);
            if (c != null)
            {
                if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
                list.Add(c);
            }
        }
        return list.Count > 0 ? list.ToArray() : null;
    }

    private static AudioClip LoadPreloadedClip(string resourcePath)
    {
        AudioClip c = Resources.Load<AudioClip>(resourcePath);
        if (c != null && c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();
        return c;
    }

    private static AudioClip LoadTrimmedClip(string resourcePath, float onsetThreshold, float maxLength, string clipName)
    {
        AudioClip raw = Resources.Load<AudioClip>(resourcePath);
        if (raw == null) return null;
        if (raw.loadState != AudioDataLoadState.Loaded) raw.LoadAudioData();
        return SliceTrimmedShot(raw, onsetThreshold, maxLength, clipName);
    }

    private static AudioClip SliceTrimmedShot(AudioClip src, float onsetThreshold, float maxLength, string clipName)
    {
        try
        {
            int channels = Mathf.Max(1, src.channels);
            int freq = Mathf.Max(8000, src.frequency);
            int totalFrames = src.samples;
            float[] raw = new float[totalFrames * channels];
            if (!src.GetData(raw, 0)) return src;

            int onsetFrame = 0;
            for (int f = 0; f < totalFrames; f++)
            {
                float peak = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                {
                    float v = Mathf.Abs(raw[baseIdx + c]);
                    if (v > peak) peak = v;
                }
                if (peak >= onsetThreshold)
                {
                    onsetFrame = Mathf.Max(0, f - Mathf.RoundToInt(freq * 0.004f));
                    break;
                }
            }

            int sliceFrames = Mathf.Min(totalFrames - onsetFrame, Mathf.RoundToInt(freq * maxLength));
            if (sliceFrames < 512) return src;

            float[] mono = new float[sliceFrames];
            int fadeFrames = Mathf.Min(sliceFrames, Mathf.RoundToInt(freq * 0.05f));
            int fadeStart = sliceFrames - fadeFrames;

            for (int i = 0; i < sliceFrames; i++)
            {
                int srcBase = (onsetFrame + i) * channels;
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += raw[srcBase + c];
                float sample = sum / channels;

                if (i >= fadeStart && fadeFrames > 0)
                {
                    float u = 1f - ((i - fadeStart) / (float)fadeFrames);
                    sample *= u * u * u;
                }

                mono[i] = sample;
            }

            AudioClip trimmed = AudioClip.Create(clipName, sliceFrames, 1, freq, false);
            trimmed.SetData(mono, 0);
            return trimmed;
        }
        catch
        {
            return src;
        }
    }

    /// <summary>
    /// Haqiqiy yozib olingan o'q ovozi PCM namunasi asosida har bir kalibr uchun alohida xarakterli tovush yaratadi:
    /// AK-74M (og'ir metall zarb), SMG (tez 9mm), Pistolet (quruq 9mm), DMR (7.62), Snayper (.338 uzoq aks-sado).
    /// </summary>
    private static AudioClip BuildShapedWeaponShot(
        AudioClip src,
        float pitchMul,
        float lowPunch,
        float metallicClank,
        float echoDelaySec,
        float echoGain,
        float outDurationSec,
        float drive,
        string clipName)
    {
        if (src == null) return null;
        try
        {
            int channels = Mathf.Max(1, src.channels);
            int freq = Mathf.Max(8000, src.frequency);
            int srcFrames = src.samples;
            if (srcFrames < 256) return src;

            float[] raw = new float[srcFrames * channels];
            if (!src.GetData(raw, 0)) return src;

            float[] monoSrc = new float[srcFrames];
            for (int i = 0; i < srcFrames; i++)
            {
                float sum = 0f;
                int b = i * channels;
                for (int c = 0; c < channels; c++) sum += raw[b + c];
                monoSrc[i] = sum / channels;
            }

            int outFrames = Mathf.Max(512, Mathf.RoundToInt(freq * outDurationSec));
            float[] dst = new float[outFrames];
            int echoOffset = Mathf.Max(64, Mathf.RoundToInt(freq * echoDelaySec));
            float bassPhase = 0f;
            float boltPhase = 0f;
            float lpEcho = 0f;

            for (int i = 0; i < outFrames; i++)
            {
                float sec = i / (float)freq;
                float srcPos = i * pitchMul;
                float s = 0f;
                if (srcPos < srcFrames - 1)
                {
                    int idx0 = (int)srcPos;
                    float frac = srcPos - idx0;
                    s = Mathf.Lerp(monoSrc[idx0], monoSrc[idx0 + 1], frac);
                }

                // Past chastotali kalibr zarbasi (chest thump):
                float bassHz = Mathf.Lerp(145f, 44f, Mathf.Clamp01(sec * 14f));
                bassPhase += (bassHz * Mathf.PI * 2f) / freq;
                float punch = Mathf.Sin(bassPhase) * Mathf.Exp(-sec * 24f) * lowPunch;

                // Zatvor/bolt metall chertishi (AK/SMG/Pistolet xarakteri):
                boltPhase += (2350f * Mathf.PI * 2f) / freq;
                float clank = Mathf.Sin(boltPhase) * Mathf.Exp(-Mathf.Abs(sec - 0.018f) * 180f) * metallicClank;

                float mixed = (s + punch + clank) * drive;
                // Yumshoq analog to'yinish (clipping o'rniga real otishma siqilishi):
                float shaped = mixed / (1f + Mathf.Abs(mixed) * 0.65f);

                // Uzoq shahar/bunker aks-sadoli quyruq (slapback tail):
                if (i >= echoOffset)
                {
                    lpEcho = Mathf.Lerp(lpEcho, dst[i - echoOffset], 0.22f);
                    shaped += lpEcho * echoGain;
                }

                // Oxirida silliq so'nish (chertmasligi uchun):
                float fadeLen = Mathf.Min(0.08f, outDurationSec * 0.25f);
                if (sec > outDurationSec - fadeLen)
                {
                    float u = Mathf.Clamp01((outDurationSec - sec) / fadeLen);
                    shaped *= u * u;
                }

                dst[i] = Mathf.Clamp(shaped, -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create(clipName, outFrames, 1, freq, false);
            clip.SetData(dst, 0);
            return clip;
        }
        catch
        {
            return src;
        }
    }

    public static AudioClip GetRealReloadClip()
    {
        EnsureRealClipsLoaded();
        return realReloadClip;
    }

    public static AudioClip GetMetroAmbientClip()
    {
        EnsureRealClipsLoaded();
        return realMetroAmbientClip;
    }

    public static AudioClip GetFlashlightClickClip()
    {
        EnsureRealClipsLoaded();
        return realFlashlightClickClip != null ? realFlashlightClickClip : GetReloadMagOutClip(WeaponId.ACR);
    }

    public static AudioClip GetTerminalHackClip()
    {
        EnsureRealClipsLoaded();
        return realTerminalHackClip != null ? realTerminalHackClip : GetReloadMagInClip(WeaponId.ACR);
    }

    public static AudioClip GetLaserGateDownClip()
    {
        EnsureRealClipsLoaded();
        return realLaserGateDownClip != null ? realLaserGateDownClip : GetDoorOpenClip(false);
    }

    public static AudioClip GetSupplyPickupClip()
    {
        EnsureRealClipsLoaded();
        return realSupplyPickupClip != null ? realSupplyPickupClip : GetReloadMagInClip(WeaponId.M16A3);
    }

    public static AudioClip GetKnifeStabClip()
    {
        EnsureRealClipsLoaded();
        if (realKnifeStabClip != null) return realKnifeStabClip;
        if (knifeStabFallbackClip != null) return knifeStabFallbackClip;

        const float duration = 0.28f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x91E10DA5u;
        float lp = 0f;
        float phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.24f);
            float slash = (noise - lp) * Mathf.Exp(-t * 24f) * 0.65f;
            float freq = Mathf.Lerp(150f, 38f, Mathf.Pow(t, 0.45f));
            phase += (freq * Mathf.PI * 2f) / SampleRate;
            float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 16f) * 0.72f;
            data[i] = Mathf.Clamp((slash + thud) * 0.90f, -1f, 1f);
        }

        knifeStabFallbackClip = CreateClip("Tactical_KnifeStab", data);
        return knifeStabFallbackClip;
    }

    public static AudioClip GetDoorOpenClip(bool opening)
    {
        if (opening && doorOpenClip != null) return doorOpenClip;
        if (!opening && doorCloseClip != null) return doorCloseClip;

        // Haqiqiy og'ir harbiy/sanoat bunker eshigi (44.1 kHz):
        // 1) Temir qulf siljishi (clunk) + 2) Pnevmatik havo chiqishi (pssshhh!) +
        // 3) Po'lat relsda og'ir surilish g'ichirlashi + 4) Oxirida og'ir rezina-temir urilish (thud)!
        float duration = opening ? 0.72f : 0.62f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = opening ? 0x62A4C19Eu : 0x41B9D37Cu;
        float rumbleLp = 0f;
        float hissLp = 0f;
        float hissHp = 0f;
        float prevNoise = 0f;
        float motorPhase = 0f;
        float clunkPhase = 0f;
        float slamPhase = 0f;

        for (int i = 0; i < n; i++)
        {
            float sec = i / (float)SampleRate;
            float t = i / (float)n;
            float noise = NextNoise(ref seed);

            // Past chastotali temir rels tebranishi (60-180 Hz):
            rumbleLp = Mathf.Lerp(rumbleLp, noise, 0.045f);
            // Yuqori chastotali pnevmatik havo shivirlashi (hiss):
            hissHp = 0.86f * (hissHp + noise - prevNoise);
            prevNoise = noise;
            hissLp = Mathf.Lerp(hissLp, hissHp, 0.32f);

            // 1. Og'ir qulf ochilishi / temir zarba (0.00 .. 0.08s):
            clunkPhase += (Mathf.Lerp(140f, 58f, Mathf.Clamp01(sec / 0.08f)) * 2f * Mathf.PI) / SampleRate;
            float unlatchEnv = Mathf.Exp(-sec * 42f);
            float clunk = (Mathf.Sin(clunkPhase) * 0.55f + hissLp * 0.45f) * unlatchEnv;

            // 2. Pnevmatik havo bosimi chiqishi ("Psssshh!" — 0.03 .. 0.28s):
            float hissEnv = 0f;
            if (opening && sec >= 0.025f && sec <= 0.30f)
            {
                float u = (sec - 0.025f) / 0.275f;
                hissEnv = Mathf.Pow(u, 0.25f) * Mathf.Exp(-u * 4.2f);
            }
            else if (!opening && sec >= 0.02f && sec <= 0.18f)
            {
                float u = (sec - 0.02f) / 0.16f;
                hissEnv = Mathf.Pow(u, 0.25f) * Mathf.Exp(-u * 5.0f) * 0.65f;
            }
            float pneumaticHiss = hissLp * hissEnv * 0.58f;

            // 3. Og'ir temir eshikning relsda surilishi (0.06 .. 0.85 normTime):
            float slideEnv = 0f;
            if (t >= 0.06f && t <= 0.88f)
            {
                float su = (t - 0.06f) / 0.82f;
                slideEnv = Mathf.Sin(su * Mathf.PI);
            }
            float motorFreq = opening ? Mathf.Lerp(68f, 92f, t) : Mathf.Lerp(88f, 58f, t);
            motorPhase += (motorFreq * 2f * Mathf.PI) / SampleRate;
            float railGrind = (rumbleLp * 2.6f + Mathf.Sin(motorPhase) * 0.14f + Mathf.Sin(motorPhase * 2.02f) * 0.07f + (hissLp * 0.14f)) * slideEnv;

            // 4. Oxirida eshik to'xtash / qulflanish og'ir zarbasi:
            float stopStart = opening ? 0.82f : 0.78f;
            float slam = 0f;
            if (t >= stopStart)
            {
                float lt = (t - stopStart) * duration;
                slamPhase += (Mathf.Lerp(115f, 42f, Mathf.Clamp01(lt / 0.10f)) * 2f * Mathf.PI) / SampleRate;
                float slamPower = opening ? 0.52f : 0.92f;
                float slamEnv = Mathf.Exp(-lt * (opening ? 34f : 26f));
                slam = (Mathf.Sin(slamPhase) * 0.72f + rumbleLp * 1.4f + hissLp * 0.30f) * slamEnv * slamPower;
            }

            float sample = clunk + pneumaticHiss + railGrind * 0.72f + slam;
            data[i] = Mathf.Clamp((float)System.Math.Tanh(sample * 1.35f) * 0.92f, -1f, 1f);
        }

        if (opening)
        {
            doorOpenClip = CreateClip("Tactical_HeavyDoorOpen", data);
            return doorOpenClip;
        }

        doorCloseClip = CreateClip("Tactical_HeavyDoorClose", data);
        return doorCloseClip;
    }

    public static AudioClip GetRifleShotClip()
    {
        EnsureRealClipsLoaded();
        if (realShotClip != null) return realShotClip;
        if (rifleShotClip != null) return rifleShotClip;

        const float duration = 0.18f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x51A7F00Du;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.35f);

            float freq = Mathf.Lerp(200f, 48f, Mathf.Pow(t, 0.35f));
            phase += (freq * Mathf.PI * 2f) / SampleRate;

            float crack = noise * Mathf.Exp(-t * 36f);
            float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 20f);
            float tail = lp * Mathf.Exp(-t * 13f);

            data[i] = Mathf.Clamp((crack * 0.65f + thump * 0.62f + tail * 0.35f) * 0.85f, -1f, 1f);
        }

        rifleShotClip = CreateClip("Tactical_RifleShot", data);
        return rifleShotClip;
    }

    public static AudioClip GetWeaponFireClip(WeaponId weaponId)
    {
        EnsureRealClipsLoaded();
        switch (weaponId)
        {
            case WeaponId.ACR:
                return realAcrSilencedClip != null ? realAcrSilencedClip : GetRifleShotClip();
            case WeaponId.AK74M:
                return realAk74mShotClip != null ? realAk74mShotClip : GetRifleShotClip();
            case WeaponId.Smg:
                return realSmgShotClip != null ? realSmgShotClip : GetRifleShotClip();
            case WeaponId.TacticalPistol:
                return realPistolShotClip != null ? realPistolShotClip : GetRifleShotClip();
            case WeaponId.M4DMR:
                return realDmrShotClip != null ? realDmrShotClip : GetRifleShotClip();
            case WeaponId.SniperRifle:
                return realSniperShotClip != null ? realSniperShotClip : (realSaigaShotgunClip != null ? realSaigaShotgunClip : GetRifleShotClip());
            case WeaponId.Saiga:
                return realSaigaShotgunClip != null ? realSaigaShotgunClip : GetRifleShotClip();
            default:
                return GetRifleShotClip();
        }
    }

    public static AudioClip GetReloadMagOutClip()
    {
        return GetReloadMagOutClip(WeaponId.M16A3);
    }

    public static AudioClip GetReloadMagOutClip(WeaponId weaponId)
    {
        EnsureRealClipsLoaded();
        switch (weaponId)
        {
            case WeaponId.ACR:
                if (realAcrMagOut != null) return realAcrMagOut;
                break;
            case WeaponId.Saiga:
                if (realSaigaMagOut != null) return realSaigaMagOut;
                break;
            default:
                if (realM4MagOut != null) return realM4MagOut;
                break;
        }
        return GetProceduralReloadMagOutClip();
    }

    public static AudioClip GetReloadMagInClip()
    {
        return GetReloadMagInClip(WeaponId.M16A3);
    }

    public static AudioClip GetReloadMagInClip(WeaponId weaponId)
    {
        EnsureRealClipsLoaded();
        switch (weaponId)
        {
            case WeaponId.ACR:
                if (realAcrMagIn != null) return realAcrMagIn;
                break;
            case WeaponId.Saiga:
                if (realSaigaMagIn != null) return realSaigaMagIn;
                break;
            default:
                if (realM4MagIn != null) return realM4MagIn;
                break;
        }
        return GetProceduralReloadMagInClip();
    }

    public static AudioClip GetReloadBoltRackClip()
    {
        return GetReloadBoltRackClip(WeaponId.M16A3);
    }

    public static AudioClip GetReloadBoltRackClip(WeaponId weaponId)
    {
        EnsureRealClipsLoaded();
        switch (weaponId)
        {
            case WeaponId.ACR:
                if (realAcrBolt != null) return realAcrBolt;
                break;
            case WeaponId.Saiga:
                if (realSaigaBolt != null) return realSaigaBolt;
                break;
            default:
                if (realM4Bolt != null) return realM4Bolt;
                break;
        }
        return GetProceduralReloadBoltRackClip();
    }

    private static AudioClip GetProceduralReloadMagOutClip()
    {
        if (reloadMagOutClip != null) return reloadMagOutClip;

        const float duration = 0.18f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x13579BDFu;
        float phase = 0f;
        float prev = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            float hp = noise - prev * 0.72f;
            prev = noise;

            phase += (980f * Mathf.PI * 2f) / SampleRate;
            float latchClick = Mathf.Sin(phase) * Mathf.Exp(-t * 65f) * 0.55f;
            float slideEnv = Mathf.Sin(Mathf.Clamp01(t / 0.85f) * Mathf.PI) * Mathf.Exp(-t * 6f);
            float slide = hp * slideEnv * 0.38f;

            data[i] = Mathf.Clamp(latchClick + slide, -1f, 1f);
        }

        reloadMagOutClip = CreateClip("Tactical_ReloadMagOut", data);
        return reloadMagOutClip;
    }

    private static AudioClip GetProceduralReloadMagInClip()
    {
        if (reloadMagInClip != null) return reloadMagInClip;

        const float duration = 0.16f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x2468ACE1u;
        float phaseLow = 0f;
        float phaseClick = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);

            float lowFreq = Mathf.Lerp(160f, 68f, t);
            phaseLow += (lowFreq * Mathf.PI * 2f) / SampleRate;
            float thud = Mathf.Sin(phaseLow) * Mathf.Exp(-t * 24f) * 0.52f;

            float clickT = Mathf.Max(0f, t - 0.38f);
            phaseClick += (1350f * Mathf.PI * 2f) / SampleRate;
            float lockClack = t >= 0.38f
                ? (Mathf.Sin(phaseClick) * 0.45f + noise * 0.42f) * Mathf.Exp(-clickT * 58f)
                : 0f;

            data[i] = Mathf.Clamp(thud + lockClack, -1f, 1f);
        }

        reloadMagInClip = CreateClip("Tactical_ReloadMagIn", data);
        return reloadMagInClip;
    }

    private static AudioClip GetProceduralReloadBoltRackClip()
    {
        if (reloadBoltRackClip != null) return reloadBoltRackClip;

        const float duration = 0.26f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x7F4A7C15u;
        float p1 = 0f;
        float p2 = 0f;
        float prev = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            float hp = noise - prev * 0.78f;
            prev = noise;

            p1 += (1150f * Mathf.PI * 2f) / SampleRate;
            float pull = (Mathf.Sin(p1) * 0.35f + hp * 0.50f) * Mathf.Exp(-t * 28f);

            float t2 = Mathf.Max(0f, t - 0.42f);
            p2 += (820f * Mathf.PI * 2f) / SampleRate;
            float slam = t >= 0.42f
                ? (Mathf.Sin(p2) * 0.58f + hp * 0.55f) * Mathf.Exp(-t2 * 34f)
                : 0f;

            data[i] = Mathf.Clamp(pull + slam, -1f, 1f);
        }

        reloadBoltRackClip = CreateClip("Tactical_ReloadBoltRack", data);
        return reloadBoltRackClip;
    }

    public static AudioClip GetFootstepClip(int variant)
    {
        EnsureRealClipsLoaded();
        if (realFootstepClip != null) return realFootstepClip;

        if (footstepClips == null)
        {
            footstepClips = new AudioClip[3];
        }

        int idx = Mathf.Abs(variant) % 3;
        if (footstepClips[idx] != null) return footstepClips[idx];

        const float duration = 0.10f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = (uint)(0xA5A50001 + idx * 7919);
        float phase = 0f;
        float lp = 0f;

        float startFreq = 124f + idx * 8f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.28f);

            float freq = Mathf.Lerp(startFreq, 42f, Mathf.Pow(t, 0.45f));
            phase += (freq * Mathf.PI * 2f) / SampleRate;

            float heel = Mathf.Sin(phase) * Mathf.Exp(-t * 28f) * 0.65f;
            float scuff = (noise - lp) * Mathf.Exp(-t * 22f) * 0.38f;
            float rustle = lp * Mathf.Exp(-t * 16f) * 0.22f;

            data[i] = Mathf.Clamp((heel + scuff + rustle) * 0.85f, -1f, 1f);
        }

        footstepClips[idx] = CreateClip("Tactical_Footstep_" + idx, data);
        return footstepClips[idx];
    }

    public static AudioClip GetJumpTakeoffClip()
    {
        if (jumpTakeoffClip != null) return jumpTakeoffClip;

        const float duration = 0.16f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x3C6EF372u;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.18f);

            float freq = Mathf.Lerp(85f, 145f, t);
            phase += (freq * Mathf.PI * 2f) / SampleRate;

            float push = Mathf.Sin(phase) * Mathf.Exp(-t * 22f) * 0.48f;
            float whoosh = lp * Mathf.Sin(t * Mathf.PI) * 0.42f;

            data[i] = Mathf.Clamp(push + whoosh, -1f, 1f);
        }

        jumpTakeoffClip = CreateClip("Tactical_JumpTakeoff", data);
        return jumpTakeoffClip;
    }

    public static AudioClip GetLandImpactClip()
    {
        EnsureRealClipsLoaded();
        if (realLandImpactClip != null) return realLandImpactClip;
        if (landImpactClip != null) return landImpactClip;

        const float duration = 0.22f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0xBB67AE85u;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.22f);

            float freq = Mathf.Lerp(110f, 32f, Mathf.Pow(t, 0.4f));
            phase += (freq * Mathf.PI * 2f) / SampleRate;

            float heavyThump = Mathf.Sin(phase) * Mathf.Exp(-t * 16f) * 0.72f;
            float grit = (noise - lp) * Mathf.Exp(-t * 24f) * 0.35f;
            float rattle = t > 0.25f ? lp * Mathf.Exp(-(t - 0.25f) * 18f) * 0.25f : 0f;

            data[i] = Mathf.Clamp((heavyThump + grit + rattle) * 0.90f, -1f, 1f);
        }

        landImpactClip = CreateClip("Tactical_LandImpact", data);
        return landImpactClip;
    }

    public static AudioClip GetHitmarkerClip(bool headshot)
    {
        if (headshot)
        {
            if (hitHeadClip != null) return hitHeadClip;

            const float duration = 0.075f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[n];
            uint seed = 0x55AA1234u;
            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                p1 += (2800f * Mathf.PI * 2f) / SampleRate;
                p2 += (4200f * Mathf.PI * 2f) / SampleRate;
                float ping = (Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.40f) * Mathf.Exp(-t * 36f);
                float tick = NextNoise(ref seed) * Mathf.Exp(-t * 95f) * 0.55f;
                data[i] = Mathf.Clamp((ping + tick) * 0.78f, -1f, 1f);
            }

            hitHeadClip = CreateClip("Tactical_HitHeadshot", data);
            return hitHeadClip;
        }

        if (hitBodyClip != null) return hitBodyClip;

        // Call of Duty uslubidagi quruq 32 ms "tik" tegish belgisi (hech qanday "aaa" yoki vokal ohangsiz!):
        const float bDuration = 0.032f;
        int bn = Mathf.RoundToInt(SampleRate * bDuration);
        float[] bData = new float[bn];
        uint bSeed = 0x11223344u;
        float hp = 0f;
        float prev = 0f;

        for (int i = 0; i < bn; i++)
        {
            float t = i / (float)bn;
            float raw = NextNoise(ref bSeed);
            hp = 0.78f * (hp + raw - prev);
            prev = raw;
            float snap = hp * Mathf.Exp(-t * 78f) * 0.85f;
            bData[i] = Mathf.Clamp(snap * 0.72f, -1f, 1f);
        }

        hitBodyClip = CreateClip("Tactical_HitBody", bData);
        return hitBodyClip;
    }

    public static AudioClip GetHurtClip()
    {
        if (hurtClip != null) return hurtClip;

        const float duration = 0.12f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x89ABCDEFu;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            lp = Mathf.Lerp(lp, NextNoise(ref seed), 0.16f);
            float freq = Mathf.Lerp(135f, 44f, t);
            phase += (freq * Mathf.PI * 2f) / SampleRate;
            data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.65f + lp * 0.45f) * Mathf.Exp(-t * 22f) * 0.85f, -1f, 1f);
        }

        hurtClip = CreateClip("Tactical_Hurt", data);
        return hurtClip;
    }

    public static AudioClip GetSoldierDeathClip(int variant)
    {
        EnsureRealClipsLoaded();
        if (realSoldierDeathClips != null && realSoldierDeathClips.Length > 0)
        {
            int idx = Mathf.Abs(variant) % realSoldierDeathClips.Length;
            if (realSoldierDeathClips[idx] != null) return realSoldierDeathClips[idx];
            for (int i = 0; i < realSoldierDeathClips.Length; i++)
            {
                if (realSoldierDeathClips[i] != null) return realSoldierDeathClips[i];
            }
        }

        if (soldierDeathFallbackClip != null) return soldierDeathFallbackClip;

        const float duration = 0.55f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x71E2A93Du;
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            lp = Mathf.Lerp(lp, NextNoise(ref seed), 0.08f);
            float f = Mathf.Lerp(145f, 78f, t);
            phase += (f * Mathf.PI * 2f) / SampleRate;
            float voice = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2.02f) * 0.25f + lp * 0.30f);
            float env = Mathf.Sin(Mathf.Min(1f, t * 6f) * (Mathf.PI * 0.5f)) * Mathf.Exp(-t * 3.8f);
            data[i] = Mathf.Clamp(voice * env * 0.85f, -1f, 1f);
        }
        soldierDeathFallbackClip = CreateClip("Tactical_SoldierDeathFallback", data);
        return soldierDeathFallbackClip;
    }

    public static AudioClip GetSoldierHitPainClip()
    {
        EnsureRealClipsLoaded();
        if (realSoldierHitPainClip != null) return realSoldierHitPainClip;
        return GetSoldierDeathClip(0);
    }

    public static AudioClip GetBodyFallClip()
    {
        EnsureRealClipsLoaded();
        if (realBodyFallClip != null) return realBodyFallClip;
        if (bodyFallClip != null) return bodyFallClip;

        const float duration = 0.22f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x4C19B8A3u;
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, noise, 0.20f);
            float f = Mathf.Lerp(110f, 34f, Mathf.Pow(t, 0.42f));
            phase += (f * Mathf.PI * 2f) / SampleRate;
            float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 17f) * 0.78f;
            float gear = (noise - lp) * Mathf.Exp(-t * 20f) * 0.34f;
            data[i] = Mathf.Clamp((thud + gear) * 0.90f, -1f, 1f);
        }
        bodyFallClip = CreateClip("Tactical_BodyFallImpact", data);
        return bodyFallClip;
    }

    public static AudioClip GetGlassCrackClip()
    {
        EnsureRealClipsLoaded();
        if (realGlassImpactClip != null) return realGlassImpactClip;
        if (glassCrackClip != null) return glassCrackClip;

        const float duration = 0.24f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x51A8C301u;
        float hpPrev = 0f;
        float p1 = 0f;
        float p2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            float hp = noise - hpPrev * 0.85f;
            hpPrev = noise;

            p1 += (3450f * Mathf.PI * 2f) / SampleRate;
            p2 += (5120f * Mathf.PI * 2f) / SampleRate;
            float ring = (Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.35f) * Mathf.Exp(-t * 22f);
            float snap = hp * Mathf.Exp(-t * 42f) * 0.85f;
            data[i] = Mathf.Clamp((snap + ring) * 0.90f, -1f, 1f);
        }

        glassCrackClip = CreateClip("Tactical_GlassCrack", data);
        return glassCrackClip;
    }

    public static AudioClip GetGlassShatterClip()
    {
        EnsureRealClipsLoaded();
        if (realGlassShatterClip != null) return realGlassShatterClip;
        if (glassShatterClip != null) return glassShatterClip;

        const float duration = 0.90f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x99F42B71u;
        float prev = 0f;
        float p1 = 0f;
        float p2 = 0f;
        float p3 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float noise = NextNoise(ref seed);
            float hp = noise - prev * 0.88f;
            prev = noise;

            float fMod = 1f + 0.14f * Mathf.Sin(t * 64f);
            p1 += (2950f * fMod * Mathf.PI * 2f) / SampleRate;
            p2 += (4780f * fMod * Mathf.PI * 2f) / SampleRate;
            p3 += (6620f * fMod * Mathf.PI * 2f) / SampleRate;

            float burstEnv = Mathf.Exp(-t * 28f) * 0.95f;
            float cascade = ((i % 980) < 120 ? 1.0f : 0.35f) * Mathf.Exp(-t * 3.8f);
            float tinkle = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.85f + Mathf.Sin(p3) * 0.65f) * 0.24f * cascade;
            float shatterNoise = hp * (burstEnv + cascade * 0.45f);

            data[i] = Mathf.Clamp((shatterNoise + tinkle) * 0.88f, -1f, 1f);
        }

        glassShatterClip = CreateClip("Tactical_GlassShatter", data);
        return glassShatterClip;
    }

    private static int monsterRoarIdx;
    private static AudioClip[] zombieRealMixedRoars;
    private static AudioClip zombieRealMixedHit;
    private static AudioClip zombieRealMixedDeath;

    private static AudioClip BuildZombieFromRealVoice(string resPath, float rateMul, float maxSec, string outName, uint gritSeed)
    {
        AudioClip raw = Resources.Load<AudioClip>(resPath);
        if (raw == null) return null;
        try
        {
            if (raw.loadState != AudioDataLoadState.Loaded) raw.LoadAudioData();
            int ch = Mathf.Max(1, raw.channels);
            int freq = Mathf.Max(8000, raw.frequency);
            int total = raw.samples;
            float[] buf = new float[total * ch];
            if (!raw.GetData(buf, 0)) return raw;

            int outLen = Mathf.Clamp(Mathf.RoundToInt((total / Mathf.Max(0.4f, rateMul))), 1024, Mathf.RoundToInt(freq * maxSec));
            float[] dst = new float[outLen];
            float growlPhase = 0f;
            float envFollow = 0f;
            float lp = 0f;

            for (int i = 0; i < outLen; i++)
            {
                float srcPos = i * rateMul;
                int s0 = Mathf.Clamp((int)srcPos, 0, total - 1);
                int s1 = Mathf.Min(s0 + 1, total - 1);
                float frac = srcPos - s0;

                float v0 = buf[s0 * ch];
                float v1 = buf[s1 * ch];
                float voice = Mathf.Lerp(v0, v1, frac);

                envFollow = Mathf.Lerp(envFollow, Mathf.Abs(voice), 0.008f);
                lp = Mathf.Lerp(lp, NextNoise(ref gritSeed), 0.24f);

                // Haqiqiy odam ovoziga qattiq guttural xirillash va ko'krak rezonansi qo'shiladi:
                float t = i / (float)freq;
                float fry = 58f + 16f * Mathf.Sin(2f * Mathf.PI * 19f * t);
                growlPhase += (2f * Mathf.PI * fry) / freq;
                float chestSub = Mathf.Sin(growlPhase) * 0.55f + Mathf.Sin(growlPhase * 2.02f) * 0.28f;
                float rasp = lp * 0.55f + Mathf.Sin(2f * Mathf.PI * 24f * t) * voice * 0.35f;

                float combined = voice * 0.72f + (chestSub * 0.45f + rasp * 0.50f) * Mathf.Clamp01(envFollow * 4.5f);
                float fadeOut = i > outLen - freq * 0.12f ? (outLen - i) / (freq * 0.12f) : 1f;
                dst[i] = Mathf.Clamp((float)System.Math.Tanh(combined * 1.65f) * 0.92f * Mathf.Clamp01(fadeOut), -1f, 1f);
            }
            return CreateClip(outName, dst);
        }
        catch
        {
            return raw;
        }
    }

    public static AudioClip GetMonsterRoarClip()
    {
        EnsureRealClipsLoaded();
        if (realZombieRoarClips != null && realZombieRoarClips.Length > 0)
        {
            return realZombieRoarClips[Mathf.Abs(monsterRoarIdx++) % realZombieRoarClips.Length];
        }
        if (zombieRealMixedRoars == null)
        {
            zombieRealMixedRoars = new AudioClip[]
            {
                BuildZombieFromRealVoice("Audio/Soldier_Death_1", 0.62f, 1.55f, "ZombieVoice_Roar1", 0xA11B3C5u),
                BuildZombieFromRealVoice("Audio/Soldier_Death_2", 0.58f, 1.55f, "ZombieVoice_Roar2", 0xB22C4D6u),
                BuildZombieFromRealVoice("Audio/Soldier_Death_3", 0.65f, 1.45f, "ZombieVoice_Roar3", 0xC33D5E7u)
            };
        }
        AudioClip real = zombieRealMixedRoars[Mathf.Abs(monsterRoarIdx++) % zombieRealMixedRoars.Length];
        if (real != null) return real;
        if (monsterRoarClip != null) return monsterRoarClip;

        const float duration = 1.35f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0xD38E41A7u;
        float glottalPhase = 0f;
        float f1Phase = 0f;
        float f2Phase = 0f;
        float bp1 = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float nRaw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, nRaw, 0.22f);
            bp1 = Mathf.Lerp(bp1, nRaw - lp, 0.30f);

            // Organik ovoz tebranishi (vokal-fray + xirillash):
            float fryMod = Mathf.Sin(t * 2f * Mathf.PI * 24f) * 18f + Mathf.Sin(t * 2f * Mathf.PI * 41f) * 9f;
            float baseFreq = Mathf.Lerp(118f, 56f, Mathf.Pow(t, 0.65f)) + fryMod;
            glottalPhase += baseFreq / SampleRate;
            if (glottalPhase >= 1f) glottalPhase -= 1f;

            // Arrasimon glottal impuls (oddiy sinus emas, haqiqiy bo'g'iz tembri):
            float saw = (1f - 2f * glottalPhase);
            float pulse = Mathf.Exp(-glottalPhase * 4.5f) - 0.35f;

            // 2 ta bo'g'iz rezonansi (Formant F1 ~480Hz, F2 ~1120Hz):
            f1Phase += (Mathf.Lerp(540f, 390f, t) * Mathf.PI * 2f) / SampleRate;
            f2Phase += (Mathf.Lerp(1220f, 920f, t) * Mathf.PI * 2f) / SampleRate;
            float vocal = (saw * 0.45f + pulse * 0.55f) * (0.52f + 0.32f * Mathf.Sin(f1Phase) + 0.18f * Mathf.Sin(f2Phase));

            // Xo'l xirillash va nafas shuvillashi:
            float gurgle = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 33f);
            float breath = lp * 0.48f + bp1 * (0.42f + 0.40f * gurgle);
            float env = Mathf.Sin(Mathf.Min(1f, t * 7.5f) * (Mathf.PI * 0.5f)) * Mathf.Exp(-Mathf.Max(0f, t - 0.16f) * 1.95f);

            float mixed = (vocal * 0.78f + breath * 0.62f) * env;
            data[i] = Mathf.Clamp((float)System.Math.Tanh(mixed * 1.45f) * 0.94f, -1f, 1f);
        }

        monsterRoarClip = CreateClip("Tactical_MonsterRoar", data);
        return monsterRoarClip;
    }

    private static int monsterHitIdx;
    private static int monsterDeathIdx;

    public static AudioClip GetMonsterHitClip()
    {
        EnsureRealClipsLoaded();
        if (realZombieHitClips != null && realZombieHitClips.Length > 0)
        {
            return realZombieHitClips[Mathf.Abs(monsterHitIdx++) % realZombieHitClips.Length];
        }
        if (zombieRealMixedHit == null)
        {
            zombieRealMixedHit = BuildZombieFromRealVoice("Audio/Soldier_Hit_Pain", 0.64f, 0.72f, "ZombieVoice_Hit", 0xD44E6F8u);
        }
        if (zombieRealMixedHit != null) return zombieRealMixedHit;
        if (monsterHitClip != null) return monsterHitClip;

        const float duration = 0.46f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x2B917C4Fu;
        float glottalPhase = 0f;
        float f1Phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float nRaw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, nRaw, 0.28f);

            float f = Mathf.Lerp(165f, 72f, Mathf.Pow(t, 0.55f)) + Mathf.Sin(t * 115f) * 16f;
            glottalPhase += f / SampleRate;
            if (glottalPhase >= 1f) glottalPhase -= 1f;

            f1Phase += (Mathf.Lerp(680f, 440f, t) * Mathf.PI * 2f) / SampleRate;
            float bark = (1f - 2f * glottalPhase) * (0.55f + 0.42f * Mathf.Sin(f1Phase)) + (nRaw - lp) * 0.48f + lp * 0.35f;
            float env = Mathf.Sin(Mathf.Min(1f, t * 14f) * (Mathf.PI * 0.5f)) * Mathf.Exp(-t * 4.8f);
            data[i] = Mathf.Clamp((float)System.Math.Tanh(bark * 1.5f) * env * 0.92f, -1f, 1f);
        }

        monsterHitClip = CreateClip("Tactical_MonsterHit", data);
        return monsterHitClip;
    }

    public static AudioClip GetMonsterDeathClip()
    {
        EnsureRealClipsLoaded();
        if (realZombieDeathClips != null && realZombieDeathClips.Length > 0)
        {
            return realZombieDeathClips[Mathf.Abs(monsterDeathIdx++) % realZombieDeathClips.Length];
        }
        if (zombieRealMixedDeath == null)
        {
            zombieRealMixedDeath = BuildZombieFromRealVoice("Audio/Soldier_Death_3", 0.54f, 1.65f, "ZombieVoice_Death", 0xE55F709u);
        }
        if (zombieRealMixedDeath != null) return zombieRealMixedDeath;
        if (monsterDeathClip != null) return monsterDeathClip;

        const float duration = 1.15f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x6F23A195u;
        float glottalPhase = 0f;
        float f1Phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float nRaw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, nRaw, 0.16f);

            float f = Mathf.Lerp(124f, 38f, Mathf.Pow(t, 0.62f)) + Mathf.Sin(t * 72f) * 8f;
            glottalPhase += f / SampleRate;
            if (glottalPhase >= 1f) glottalPhase -= 1f;

            f1Phase += (Mathf.Lerp(460f, 260f, t) * Mathf.PI * 2f) / SampleRate;
            float deathGroan = (1f - 2f * glottalPhase) * (0.55f + 0.35f * Mathf.Sin(f1Phase)) + lp * 0.46f;
            float env = Mathf.Sin(Mathf.Min(1f, t * 6f) * (Mathf.PI * 0.5f)) * Mathf.Exp(-t * 2.3f);
            data[i] = Mathf.Clamp((float)System.Math.Tanh(deathGroan * 1.35f) * env * 0.92f, -1f, 1f);
        }

        monsterDeathClip = CreateClip("Tactical_MonsterDeath", data);
        return monsterDeathClip;
    }

    public static AudioClip GetCarStartClip()
    {
        if (carStartClip != null) return carStartClip;

        const float duration = 0.88f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x51A9D3B7u;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float nRaw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, nRaw, 0.14f);

            // Starter aylanishi (0..0.34s) -> V8 keskin o't olishi (0.34..0.88s):
            float freq;
            float amp;
            if (t < 0.34f)
            {
                float crankPulse = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 11.5f);
                freq = 36f + crankPulse * 14f;
                amp = (0.32f + 0.42f * crankPulse) * Mathf.Sin(Mathf.Min(1f, t * 18f) * (Mathf.PI * 0.5f));
            }
            else
            {
                float u = (t - 0.34f) / 0.66f;
                float flare = Mathf.Sin(Mathf.Min(1f, u * 3.4f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.25f) * 2.1f);
                freq = Mathf.Lerp(48f, 118f, flare);
                amp = Mathf.Lerp(0.45f, 0.95f, flare);
            }

            phase += (freq * 2f * Mathf.PI) / SampleRate;
            float v8 =
                Mathf.Sin(phase) * 0.38f +
                Mathf.Sin(phase * 2f) * 0.34f +
                Mathf.Sin(phase * 3f) * 0.18f +
                Mathf.Sin(phase * 4f) * 0.24f +
                Mathf.Sin(phase * 6f) * 0.10f +
                lp * 0.22f;

            float fadeOut = t > 0.82f ? Mathf.Clamp01((1f - t) / 0.18f) : 1f;
            data[i] = Mathf.Clamp((float)System.Math.Tanh(v8 * 1.65f) * amp * fadeOut * 0.88f, -1f, 1f);
        }

        carStartClip = CreateClip("Tactical_CarStart", data);
        return carStartClip;
    }

    public static AudioClip GetCarEngineLoopClip()
    {
        EnsureRealClipsLoaded();
        if (realCarEngineClip != null) return realCarEngineClip;
        if (carEngineLoopClip != null) return carEngineLoopClip;

        // Aniq sikl soni (88 ta to'liq sikl / 1.6s = 55 Hz fundamental) -> chok bo'lmaydi:
        const float duration = 1.6f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x7E4C91A3u;
        float lp = 0f;

        // Loop chegarasida silliq shovqin uchun birinchi va oxirgi namunalarni krossfeyd qilamiz:
        float[] noiseBuf = new float[n];
        for (int i = 0; i < n; i++)
        {
            lp = Mathf.Lerp(lp, NextNoise(ref seed), 0.16f);
            noiseBuf[i] = lp;
        }
        int xfade = 512;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            noiseBuf[i] = Mathf.Lerp(noiseBuf[n - xfade + i], noiseBuf[i], w);
        }

        const float baseCycles = 88f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float p = u * baseCycles * 2f * Mathf.PI;
            float pulse = 0.84f + 0.16f * Mathf.Sin(u * 4f * 2f * Mathf.PI);

            float v8Harmonics =
                Mathf.Sin(p) * 0.36f +
                Mathf.Sin(p * 2f) * 0.34f +
                Mathf.Sin(p * 3f) * 0.18f +
                Mathf.Sin(p * 4f) * 0.28f +
                Mathf.Sin(p * 5f) * 0.09f +
                Mathf.Sin(p * 6f) * 0.14f +
                Mathf.Sin(p * 8f) * 0.08f;

            float exhaustGrowl = noiseBuf[i] * 0.24f;
            float sample = (float)System.Math.Tanh((v8Harmonics + exhaustGrowl) * 1.55f) * pulse * 0.78f;
            data[i] = Mathf.Clamp(sample, -1f, 1f);
        }

        carEngineLoopClip = CreateClip("Tactical_CarEngineLoop", data);
        return carEngineLoopClip;
    }

    public static AudioClip GetCarBrakeScreechClip()
    {
        if (carBrakeScreechClip != null) return carBrakeScreechClip;

        int n = SampleRate;
        float[] data = new float[n];
        uint seed = 0x91B2C3D5u;
        float hp = 0f;
        float prev = 0f;

        float[] hiss = new float[n];
        for (int i = 0; i < n; i++)
        {
            float r = NextNoise(ref seed);
            hp = 0.86f * (hp + r - prev);
            prev = r;
            hiss[i] = hp;
        }
        int xfade = 512;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            hiss[i] = Mathf.Lerp(hiss[n - xfade + i], hiss[i], w);
        }

        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float wob = 1f + 0.03f * Mathf.Sin(u * 14f * 2f * Mathf.PI);
            float squeal =
                Mathf.Sin(u * 890f * 2f * Mathf.PI) * 0.26f +
                Mathf.Sin(u * 1340f * 2f * Mathf.PI) * 0.20f +
                Mathf.Sin(u * 1790f * wob * 2f * Mathf.PI) * 0.10f;
            float mod = 0.72f + 0.28f * Mathf.Sin(u * 11f * 2f * Mathf.PI);
            float grit = hiss[i] * 0.36f;
            data[i] = Mathf.Clamp((squeal * mod + grit) * 0.65f, -1f, 1f);
        }

        carBrakeScreechClip = CreateClip("Tactical_CarBrakeScreech", data);
        return carBrakeScreechClip;
    }

    public static AudioClip GetCarBlinkerClickClip()
    {
        if (carBlinkerClickClip != null) return carBlinkerClickClip;

        const float duration = 0.045f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x33F19A27u;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float tap = Mathf.Sin(t * 2f * Mathf.PI * 1150f) * 0.55f + Mathf.Sin(t * 2f * Mathf.PI * 2400f) * 0.25f;
            float env = Mathf.Exp(-t * 45f);
            data[i] = Mathf.Clamp((tap + NextNoise(ref seed) * 0.18f) * env * 0.45f, -1f, 1f);
        }

        carBlinkerClickClip = CreateClip("Tactical_CarBlinkerClick", data);
        return carBlinkerClickClip;
    }

    public static AudioClip GetTruckStartClip()
    {
        if (truckStartClip != null) return truckStartClip;

        // Haqiqiy KamAZ / URAL-4320 og'ir dizel starteri: sekin kompressiya aylanishi -> gurullab o't olishi + pnevmo-tormoz chiqishi:
        const float duration = 1.25f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x9E3779B9u;
        float phase = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float nRaw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, nRaw, 0.11f);

            float freq;
            float amp;
            float knockWeight;
            if (t < 0.44f)
            {
                // Og'ir 8.2 Hz kompressiya zarbalari:
                float compPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 8.2f), 2.4f);
                freq = 24f + compPulse * 9f;
                amp = (0.30f + 0.52f * compPulse) * Mathf.Sin(Mathf.Min(1f, t * 14f) * (Mathf.PI * 0.5f));
                knockWeight = compPulse * 0.42f;
            }
            else
            {
                float u = (t - 0.44f) / 0.56f;
                float roarFlare = Mathf.Sin(Mathf.Min(1f, u * 3.0f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.22f) * 2.2f);
                freq = Mathf.Lerp(28f, 64f, roarFlare);
                amp = Mathf.Lerp(0.55f, 0.96f, roarFlare);
                knockWeight = 0.34f;
            }

            phase += (freq * 2f * Mathf.PI) / SampleRate;
            float clatter = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase * 2f), 5.0f) * Mathf.Sin(phase * 6.5f) * knockWeight;
            float diesel =
                Mathf.Sin(phase) * 0.48f +
                Mathf.Sin(phase * 2f) * 0.32f +
                Mathf.Sin(phase * 3f) * 0.18f +
                clatter +
                lp * 0.28f;

            float fadeOut = t > 0.84f ? Mathf.Clamp01((1f - t) / 0.16f) : 1f;
            data[i] = Mathf.Clamp((float)System.Math.Tanh(diesel * 1.75f) * amp * fadeOut * 0.92f, -1f, 1f);
        }

        truckStartClip = CreateClip("Tactical_TruckStart", data);
        return truckStartClip;
    }

    public static AudioClip GetTruckEngineLoopClip()
    {
        EnsureRealClipsLoaded();
        if (realTruckEngineClip != null) return realTruckEngineClip;
        if (truckEngineLoopClip != null) return truckEngineLoopClip;

        // 2.0s choksiz loop, 56 to'liq sikl = 28 Hz KamAZ/URAL-4320 og'ir dizel guvillashi + forsunka taqillashi:
        const float duration = 2.0f;
        int n = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[n];
        uint seed = 0x5C9B2A71u;
        float lp = 0f;

        float[] noiseBuf = new float[n];
        for (int i = 0; i < n; i++)
        {
            lp = Mathf.Lerp(lp, NextNoise(ref seed), 0.10f);
            noiseBuf[i] = lp;
        }
        int xfade = 768;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            noiseBuf[i] = Mathf.Lerp(noiseBuf[n - xfade + i], noiseBuf[i], w);
        }

        const float baseCycles = 56f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float p = u * baseCycles * 2f * Mathf.PI;
            float cylinderPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(p * 2f), 4.5f);

            float dieselLow =
                Mathf.Sin(p) * 0.48f +
                Mathf.Sin(p * 2f) * 0.30f +
                Mathf.Sin(p * 3f) * 0.16f +
                Mathf.Sin(p * 4f) * 0.12f;

            // Xarakterli dizel "tak-tak-tak" yonish zarbasi + engil turbo hushtagi:
            float injectorKnock = cylinderPulse * (Mathf.Sin(p * 5f) * 0.24f + Mathf.Sin(p * 7f) * 0.16f);
            float turboWhine = Mathf.Sin(u * 1120f * 2f * Mathf.PI) * 0.032f;
            float heavyExhaust = noiseBuf[i] * (0.28f + 0.18f * cylinderPulse);

            float sample = (float)System.Math.Tanh((dieselLow + injectorKnock + heavyExhaust + turboWhine) * 1.72f) * 0.85f;
            data[i] = Mathf.Clamp(sample, -1f, 1f);
        }

        truckEngineLoopClip = CreateClip("Tactical_TruckEngineLoop", data);
        return truckEngineLoopClip;
    }

    public static AudioClip GetTruckBrakeScreechClip()
    {
        if (truckBrakeAirClip != null) return truckBrakeAirClip;

        // Og'ir yuk mashinasi baraban tormoz g'ijirlashi + pnevmatik havo chiqishi ("psshhh"):
        int n = SampleRate;
        float[] data = new float[n];
        uint seed = 0x6D81C439u;
        float hp = 0f;
        float prev = 0f;
        float lp = 0f;
        float[] hiss = new float[n];
        float[] rumble = new float[n];
        for (int i = 0; i < n; i++)
        {
            float r = NextNoise(ref seed);
            hp = 0.78f * (hp + r - prev);
            prev = r;
            lp = Mathf.Lerp(lp, r, 0.12f);
            hiss[i] = hp;
            rumble[i] = lp;
        }
        int xfade = 512;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            hiss[i] = Mathf.Lerp(hiss[n - xfade + i], hiss[i], w);
            rumble[i] = Mathf.Lerp(rumble[n - xfade + i], rumble[i], w);
        }

        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float drumGroan =
                Mathf.Sin(u * 185f * 2f * Mathf.PI) * 0.24f +
                Mathf.Sin(u * 290f * 2f * Mathf.PI) * 0.16f +
                Mathf.Sin(u * 430f * 2f * Mathf.PI) * 0.08f;
            float mod = 0.70f + 0.30f * Mathf.Sin(u * 9f * 2f * Mathf.PI);
            float pneuAir = hiss[i] * 0.44f + rumble[i] * 0.24f;
            data[i] = Mathf.Clamp((drumGroan * mod + pneuAir) * 0.72f, -1f, 1f);
        }

        truckBrakeAirClip = CreateClip("Tactical_TruckAirBrake", data);
        return truckBrakeAirClip;
    }

    public static AudioClip GetHelicopterLoopClip()
    {
        EnsureRealClipsLoaded();
        if (realHeliLoopClip != null) return realHeliLoopClip;
        if (heliLoopClip != null) return heliLoopClip;

        // 44.1 kHz UH-60M Black Hawk 4 parrakli rotor: 2.0s, 35 sikl (17.5 Hz havo zarbasi + T700 turbina):
        const int sr = 44100;
        int n = sr * 2;
        float[] data = new float[n];
        uint seed = 0x41B9D20Fu;
        float lp = 0f;
        float lpAir = 0f;
        float[] air = new float[n];
        for (int i = 0; i < n; i++)
        {
            float r = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, r, 0.06f);
            lpAir = Mathf.Lerp(lpAir, r, 0.16f);
            air[i] = lp * 0.55f + lpAir * 0.45f;
        }
        int xfade = 1024;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            air[i] = Mathf.Lerp(air[n - xfade + i], air[i], w);
        }

        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float bladeAngle = u * 35f * 2f * Mathf.PI;
            float tailAngle = u * 144f * 2f * Mathf.PI;
            float slap = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(bladeAngle), 4.6f);
            float subBass =
                Mathf.Sin(bladeAngle) * 0.54f +
                Mathf.Sin(bladeAngle * 2f) * 0.28f +
                Mathf.Sin(bladeAngle * 3f) * 0.12f;
            float tailBuzz = Mathf.Sin(tailAngle) * 0.06f;
            float turbine = Mathf.Sin(u * 1580f * 2f * Mathf.PI) * 0.025f + Mathf.Sin(u * 2370f * 2f * Mathf.PI) * 0.015f;
            float bladeAir = air[i] * (0.20f + 1.25f * slap);
            float sample = (float)System.Math.Tanh((subBass * (0.58f + 0.80f * slap) + bladeAir + tailBuzz + turbine) * 1.45f) * 0.90f;
            data[i] = Mathf.Clamp(sample, -1f, 1f);
        }

        heliLoopClip = CreateClip44("Tactical_HeliLoop44", data);
        return heliLoopClip;
    }

    public static AudioClip GetHelicopterCannonClip()
    {
        EnsureRealClipsLoaded();
        if (realHeliCannonClip != null) return realHeliCannonClip;
        if (heliCannonClip != null) return heliCannonClip;

        // 44.1 kHz og'ir 20mm/30mm GAU-19 / M230 vertolyot avtopushkasi: keskin zarb + chuqur pnevmatik zarba + shahar aks-sadosi:
        const int sr = 44100;
        const float duration = 0.24f;
        int n = Mathf.RoundToInt(sr * duration);
        float[] data = new float[n];
        uint seed = 0x7A21C58Du;
        float lp = 0f;
        float hp = 0f;
        float prev = 0f;
        float punchPhase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.09f);
            hp = 0.82f * (hp + raw - prev);
            prev = raw;

            float f = Mathf.Lerp(145f, 32f, Mathf.Pow(t, 0.36f));
            punchPhase += (f * 2f * Mathf.PI) / sr;
            float punch = Mathf.Sin(punchPhase) * Mathf.Exp(-t * 14f);
            float boltSnap = Mathf.Sin(t * 2f * Mathf.PI * 1120f) * Mathf.Exp(-t * 68f) * 0.32f;
            float muzzleCrack = hp * Mathf.Exp(-t * 48f) * 0.85f;
            float canyonEcho = lp * Mathf.Exp(-t * 7.8f) * 0.62f;
            data[i] = Mathf.Clamp((float)System.Math.Tanh((punch * 0.90f + boltSnap + muzzleCrack + canyonEcho) * 1.95f) * 0.94f, -1f, 1f);
        }

        heliCannonClip = CreateClip44("Tactical_HeliCannon44", data);
        return heliCannonClip;
    }

    public static AudioClip GetRocketLaunchClip()
    {
        EnsureRealClipsLoaded();
        if (realRocketLaunchClip != null) return realRocketLaunchClip;
        if (rocketLaunchClip != null) return rocketLaunchClip;

        const int sr = 44100;
        const float duration = 0.92f;
        int n = Mathf.RoundToInt(sr * duration);
        float[] data = new float[n];
        uint seed = 0x8F4E29B1u;
        float lp = 0f;
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.10f);
            float hiss = raw - lp;
            phase += (Mathf.Lerp(118f, 30f, t) * 2f * Mathf.PI) / sr;
            float tubeThump = Mathf.Sin(phase) * Mathf.Exp(-t * 9.0f);
            float crackle = (raw * raw * Mathf.Sign(raw)) * 0.35f;
            float whooshEnv = Mathf.Sin(Mathf.Min(1f, t * 14f) * (Mathf.PI * 0.5f)) * Mathf.Exp(-Mathf.Max(0f, t - 0.14f) * 2.5f);
            float thrust = tubeThump * 0.92f + lp * 0.78f + hiss * 0.62f + crackle;
            data[i] = Mathf.Clamp((float)System.Math.Tanh(thrust * 1.72f) * whooshEnv * 0.96f, -1f, 1f);
        }

        rocketLaunchClip = CreateClip44("Tactical_RocketLaunch44", data);
        return rocketLaunchClip;
    }

    public static AudioClip GetRocketExplodeClip()
    {
        EnsureRealClipsLoaded();
        if (realRocketExplodeClip != null) return realRocketExplodeClip;
        if (rocketExplodeClip != null) return rocketExplodeClip;

        const int sr = 44100;
        const float duration = 1.25f;
        int n = Mathf.RoundToInt(sr * duration);
        float[] data = new float[n];
        uint seed = 0xD3917A4Bu;
        float lp = 0f;
        float rumblePhase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.045f);
            float f = Mathf.Lerp(96f, 22f, Mathf.Pow(t, 0.48f));
            rumblePhase += (f * 2f * Mathf.PI) / sr;
            float bass = Mathf.Sin(rumblePhase) * Mathf.Exp(-t * 3.4f);
            float debris = (raw - lp) * Mathf.Exp(-t * 5.2f) * 0.42f;
            float blast = lp * Mathf.Exp(-t * 2.3f);
            float env = Mathf.Sin(Mathf.Min(1f, t * 28f) * (Mathf.PI * 0.5f));
            data[i] = Mathf.Clamp((float)System.Math.Tanh((bass * 0.95f + blast * 0.95f + debris) * 1.75f) * env * 0.98f, -1f, 1f);
        }

        rocketExplodeClip = CreateClip44("Tactical_RocketExplode44", data);
        return rocketExplodeClip;
    }

    public static AudioClip GetMissileWarningBeepClip()
    {
        EnsureRealClipsLoaded();
        if (realMissileWarnClip != null) return realMissileWarnClip;
        if (missileWarnClip != null) return missileWarnClip;

        // Harbiy Apache/BlackHawk RWR raketa ogohlantirish signali (keskin ikki tonli bip):
        const int sr = 44100;
        const float duration = 0.14f;
        int n = Mathf.RoundToInt(sr * duration);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float env = Mathf.Sin(Mathf.Min(1f, t * 18f) * (Mathf.PI * 0.5f)) *
                        Mathf.Sin(Mathf.Min(1f, (1f - t) * 14f) * (Mathf.PI * 0.5f));
            float freq = t < 0.5f ? 1480f : 1960f;
            float tone = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sr)) * 0.72f
                       + Mathf.Sin(2f * Mathf.PI * (freq * 2f) * (i / (float)sr)) * 0.18f;
            data[i] = Mathf.Clamp(tone * env * 0.65f, -1f, 1f);
        }

        missileWarnClip = CreateClip44("Tactical_MissileWarn44", data);
        return missileWarnClip;
    }

    public static AudioClip GetCityAmbientClip()
    {
        EnsureRealClipsLoaded();
        if (realCityAmbientClip != null) return realCityAmbientClip;
        if (cityAmbientClip != null) return cityAmbientClip;

        // 4.0s tungi shahar shamoli + uzoq g'uvillash + sokin tungi siren aks-sadosi:
        const int sr = 44100;
        int n = sr * 4;
        float[] data = new float[n];
        uint seed = 0x2C81E73Du;
        float lp1 = 0f;
        float lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float raw = NextNoise(ref seed);
            lp1 = Mathf.Lerp(lp1, raw, 0.014f);
            lp2 = Mathf.Lerp(lp2, raw, 0.055f);
            float u = i / (float)n;
            float windSwell = 0.50f + 0.50f * Mathf.Sin(u * 2f * 2f * Mathf.PI);
            float distantCity = Mathf.Sin(u * 180f * 2f * Mathf.PI) * 0.025f;
            float sirenSweep = Mathf.Sin(u * (380f + 45f * Mathf.Sin(u * 2f * Mathf.PI)) * 2f * Mathf.PI)
                             * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * 2f * Mathf.PI)), 2f) * 0.018f;
            data[i] = Mathf.Clamp((lp1 * 0.88f * windSwell + lp2 * 0.24f + distantCity + sirenSweep) * 0.48f, -1f, 1f);
        }

        int xfade = 2048;
        for (int i = 0; i < xfade; i++)
        {
            float w = i / (float)xfade;
            data[i] = Mathf.Lerp(data[n - xfade + i], data[i], w);
        }

        cityAmbientClip = CreateClip44("Tactical_CityAmbient44", data);
        return cityAmbientClip;
    }

    /// <summary>
    /// Foydalanuvchi talabiga binoan zonadan zonaga o'tgandagi qo'shimcha ovoz/musiqa butunlay o'chirildi.
    /// </summary>
    public static AudioClip GetZoneTransitionStingerClip(int variant = 0)
    {
        return null;
    }

    /// <summary>
    /// To'siqlar ortida suhbatlashib turgan askarlarning past, tabiiy ratsiya va pichir-pichir gaplashuv foni (3D).
    /// </summary>
    public static AudioClip GetGuardChatterClip(int variant = 0)
    {
        if (guardChatterClips == null)
        {
            guardChatterClips = new AudioClip[3];
        }
        int idx = Mathf.Abs(variant) % guardChatterClips.Length;
        if (guardChatterClips[idx] != null) return guardChatterClips[idx];

        const int sr = 44100;
        const float duration = 1.45f;
        int n = Mathf.RoundToInt(sr * duration);
        float[] data = new float[n];
        uint seed = (uint)(0x9A31C5E7u + idx * 0x7729u);

        float basePitch = 112f + idx * 14f;
        float glottalPhase = 0f;
        float lp1 = 0f;
        float lp2 = 0f;
        float hp = 0f;
        float prev = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float raw = NextNoise(ref seed);
            hp = 0.78f * (hp + raw - prev);
            prev = raw;

            // Bo'g'inli (syllable) nutq ritmi (3-4 ta qisqa taktik so'zga o'xshash pichirlash):
            float syl1 = Mathf.Exp(-Mathf.Pow((t - 0.24f) / 0.11f, 2f));
            float syl2 = Mathf.Exp(-Mathf.Pow((t - 0.52f) / 0.14f, 2f));
            float syl3 = Mathf.Exp(-Mathf.Pow((t - 0.88f) / 0.12f, 2f));
            float syl4 = Mathf.Exp(-Mathf.Pow((t - 1.16f) / 0.10f, 2f));
            float speechEnv = Mathf.Clamp01(syl1 + syl2 * 0.92f + syl3 * 0.88f + syl4 * 0.75f);

            float f0 = basePitch * (1f + 0.12f * Mathf.Sin(t * 7.2f + idx) - 0.08f * (t / duration));
            glottalPhase += (2f * Mathf.PI * f0) / sr;
            float voice = Mathf.Sin(glottalPhase) * 0.55f
                        + Mathf.Sin(2f * glottalPhase) * 0.35f
                        + Mathf.Sin(3f * glottalPhase) * 0.22f
                        + Mathf.Sin(5f * glottalPhase) * 0.10f
                        + raw * 0.14f;

            // Uzoqdan eshitiladigan tabiiy bo'g'iq formant filtri (bandpass 320-1150 Hz):
            lp1 = Mathf.Lerp(lp1, voice, 0.14f);
            lp2 = Mathf.Lerp(lp2, voice, 0.025f);
            float muffledVoice = (lp1 - lp2) * speechEnv * 0.85f;

            // Ratsiya bosilgandagi mayin qisqa "kshh" boshlanish va tugash click'i:
            float squelch = 0f;
            if (t < 0.055f) squelch = hp * Mathf.Sin((t / 0.055f) * Mathf.PI) * 0.22f;
            else if (t > 1.36f && t < 1.43f) squelch = hp * Mathf.Sin(((t - 1.36f) / 0.07f) * Mathf.PI) * 0.20f;

            data[i] = Mathf.Clamp((muffledVoice + squelch) * 0.82f, -1f, 1f);
        }

        guardChatterClips[idx] = CreateClip44("Tactical_GuardChatter44_" + idx, data);
        return guardChatterClips[idx];
    }

    public static AudioClip GetWerewolfHowlClip()
    {
        if (werewolfHowlClip != null) return werewolfHowlClip;
        const int sr = 44100;
        const float dur = 1.45f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x51C3A209u;
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.08f);
            float f = u < 0.25f ? Mathf.Lerp(160f, 340f, u / 0.25f)
                    : (u < 0.65f ? 340f + 22f * Mathf.Sin(t * 19f) : Mathf.Lerp(340f, 125f, (u - 0.65f) / 0.35f));
            ph += (2f * Mathf.PI * f) / sr;
            float snarl = Mathf.Sin(ph) * 0.55f + Mathf.Sin(2f * ph) * 0.35f + Mathf.Sin(3f * ph) * 0.22f + lp * 0.48f;
            float env = Mathf.Sin(Mathf.Min(1f, u * 6f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.52f) * 3.8f);
            d[i] = Mathf.Clamp((float)System.Math.Tanh(snarl * 1.8f) * env * 0.90f, -1f, 1f);
        }
        werewolfHowlClip = CreateClip44("Creature_WerewolfHowl44", d);
        return werewolfHowlClip;
    }

    public static AudioClip GetArachnidChitterClip()
    {
        if (arachnidChitterClip != null) return arachnidChitterClip;
        const int sr = 44100;
        const float dur = 0.72f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x7D21E901u;
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            hp = 0.76f * (hp + raw - prev);
            prev = raw;
            float clicks = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 24f * t)), 8f);
            float hiss = hp * (0.45f + 0.95f * clicks) + Mathf.Sin(2f * Mathf.PI * (2450f + 420f * Mathf.Sin(t * 48f)) * t) * clicks * 0.42f;
            float env = Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.2f);
            d[i] = Mathf.Clamp(hiss * env * 0.90f, -1f, 1f);
        }
        arachnidChitterClip = CreateClip44("Creature_ArachnidChitter44", d);
        return arachnidChitterClip;
    }

    public static AudioClip GetAcidSpitClip()
    {
        if (acidSpitClip != null) return acidSpitClip;
        const int sr = 44100;
        const float dur = 0.48f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x3A91C07Du;
        float lp = 0f, hp = 0f, prev = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.14f);
            hp = 0.78f * (hp + raw - prev);
            prev = raw;
            ph += (2f * Mathf.PI * Mathf.Lerp(320f, 940f, u)) / sr;
            float wet = (hp * 0.65f + lp * 0.45f) * (0.7f + 0.3f * Mathf.Sin(t * 85f)) + Mathf.Sin(ph) * 0.25f;
            float env = Mathf.Sin(Mathf.Min(1f, u * 12f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 3.8f);
            d[i] = Mathf.Clamp((float)System.Math.Tanh(wet * 1.7f) * env * 0.92f, -1f, 1f);
        }
        acidSpitClip = CreateClip44("Creature_AcidSpit44", d);
        return acidSpitClip;
    }

    public static AudioClip GetAcidSplashClip()
    {
        if (acidSplashClip != null) return acidSplashClip;
        const int sr = 44100;
        const float dur = 0.85f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x8C51F42Au;
        float hp = 0f, lp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.12f);
            hp = 0.82f * (hp + raw - prev);
            prev = raw;
            float splat = lp * Mathf.Exp(-u * 12f) * 0.85f;
            float sizzle = hp * (0.55f + 0.45f * Mathf.Sin(t * 110f)) * Mathf.Exp(-u * 2.4f) * 0.65f;
            d[i] = Mathf.Clamp((splat + sizzle) * 0.92f, -1f, 1f);
        }
        acidSplashClip = CreateClip44("Creature_AcidSplash44", d);
        return acidSplashClip;
    }

    public static AudioClip GetTitanRoarClip()
    {
        if (titanRoarClip != null) return titanRoarClip;
        const int sr = 44100;
        const float dur = 1.65f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x1F93D4E1u;
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.055f);
            float f = Mathf.Lerp(92f, 44f, Mathf.Pow(u, 0.65f)) + 8f * Mathf.Sin(t * 28f);
            ph += (2f * Mathf.PI * f) / sr;
            float growl = Mathf.Sin(ph) * 0.72f + Mathf.Sin(2f * ph) * 0.44f + Mathf.Sin(3f * ph) * 0.25f + lp * 0.75f;
            float env = Mathf.Sin(Mathf.Min(1f, u * 8f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, u - 0.35f) * 2.6f);
            d[i] = Mathf.Clamp((float)System.Math.Tanh(growl * 1.9f) * env * 0.96f, -1f, 1f);
        }
        titanRoarClip = CreateClip44("Creature_TitanRoar44", d);
        return titanRoarClip;
    }

    public static AudioClip GetGroundSlamClip()
    {
        if (groundSlamClip != null) return groundSlamClip;
        const int sr = 44100;
        const float dur = 0.95f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0xA42E91C7u;
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.05f);
            ph += (2f * Mathf.PI * Mathf.Lerp(115f, 24f, Mathf.Pow(u, 0.38f))) / sr;
            float boom = Mathf.Sin(ph) * Mathf.Exp(-u * 4.5f) * 0.95f;
            float crack = (raw - lp) * Mathf.Exp(-u * 14f) * 0.65f;
            float rumble = lp * Mathf.Exp(-u * 3.0f) * 0.85f;
            d[i] = Mathf.Clamp((float)System.Math.Tanh((boom + crack + rumble) * 1.75f) * 0.98f, -1f, 1f);
        }
        groundSlamClip = CreateClip44("Creature_GroundSlam44", d);
        return groundSlamClip;
    }

    public static AudioClip GetMechStepClip()
    {
        if (mechStepClip != null) return mechStepClip;
        const int sr = 44100;
        const float dur = 0.32f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0x62C8A103u;
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            lp = Mathf.Lerp(lp, raw, 0.09f);
            ph += (2f * Mathf.PI * Mathf.Lerp(105f, 36f, u)) / sr;
            float stomp = Mathf.Sin(ph) * Mathf.Exp(-u * 10f) * 0.85f;
            float clang = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-u * 18f) * 0.32f;
            float hydro = (raw - lp) * Mathf.Exp(-u * 8f) * 0.25f;
            d[i] = Mathf.Clamp((float)System.Math.Tanh((stomp + clang + hydro) * 1.6f) * 0.92f, -1f, 1f);
        }
        mechStepClip = CreateClip44("Creature_MechStep44", d);
        return mechStepClip;
    }

    public static AudioClip GetBulletWhizClip()
    {
        if (bulletWhizClip != null) return bulletWhizClip;
        const int sr = 44100;
        const float dur = 0.20f;
        int n = Mathf.RoundToInt(sr * dur);
        float[] d = new float[n];
        uint seed = 0xE714C29Du;
        float hp = 0f, prev = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float u = t / dur;
            float raw = NextNoise(ref seed);
            hp = 0.84f * (hp + raw - prev);
            prev = raw;
            ph += (2f * Mathf.PI * Mathf.Lerp(2800f, 720f, u)) / sr;
            float snap = hp * Mathf.Exp(-Mathf.Abs(u - 0.16f) * 28f) * 0.88f;
            float zip = Mathf.Sin(ph) * Mathf.Sin(u * Mathf.PI) * 0.28f;
            d[i] = Mathf.Clamp((snap + zip) * 0.86f, -1f, 1f);
        }
        bulletWhizClip = CreateClip44("Combat_BulletWhiz44", d);
        return bulletWhizClip;
    }

    private static float NextNoise(ref uint seed)
    {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return ((seed & 0xFFFFu) / 32768f) - 1f;
    }

    private static AudioClip CreateClip(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateClip44(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, 44100, false);
        clip.SetData(data, 0);
        return clip;
    }
}
