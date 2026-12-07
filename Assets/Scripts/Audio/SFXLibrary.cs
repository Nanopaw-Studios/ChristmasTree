using UnityEngine;

namespace ChristmasTree
{
    [CreateAssetMenu(fileName = "SFXLibrary", menuName = "Christmas Tree/SFX Library")]
    public class SFXLibrary : ScriptableObject
    {
        [Header("Core / Interaction")]
        public AudioClip SFX_Pickup;
        public AudioClip SFX_Drop;
        public AudioClip SFX_Throw;
        public AudioClip SFX_AttachBranch;
        public AudioClip SFX_AttachBauble;
        public AudioClip SFX_AttachLights;
        public AudioClip SFX_AttachStar;
        public AudioClip SFX_Detach;
        public AudioClip SFX_LogCreak;
        public AudioClip SFX_LogThud;
        public AudioClip SFX_BoostBoing;
        public AudioClip SFX_SwitchClunk;
        public AudioClip SFX_SwitchLocked;
        public AudioClip SFX_RippleChime;
        public AudioClip SFX_FinaleMusic;

        [Header("Shifts & Player")]
        public AudioClip SFX_BedtimeWarning;
        public AudioClip SFX_CountdownTick;
        public AudioClip SFX_QuartersLocked;
        public AudioClip SFX_WakeUpChime;
        public AudioClip SFX_TiredBreath;
        public AudioClip SFX_Footstep;
        public AudioClip SFX_Jump;
        public AudioClip SFX_Land;

        [Header("Nursery & Tools")]
        public AudioClip SFX_PlantSapling;
        public AudioClip SFX_WaterPour;
        public AudioClip SFX_TreeGrown;
        public AudioClip SFX_AxeSwing;
        public AudioClip SFX_AxeChop;
        public AudioClip SFX_AxeCleave;
        public AudioClip SFX_KnifeScrape;
        public AudioClip SFX_KnifeSlip;
        public AudioClip SFX_ShearsSnap;
        public AudioClip SFX_SawStroke;
        public AudioClip SFX_StumpClear;
        public AudioClip SFX_ToolUnlocked;

        [Header("Warehouse Door")]
        public AudioClip SFX_DoorLatch;
        public AudioClip SFX_DoorGroan;
        public AudioClip SFX_DoorRumble;
        public AudioClip SFX_DoorSlam;

        private static SFXLibrary _cached;

        public static SFXLibrary Load()
        {
            if (_cached == null)
                _cached = Resources.Load<SFXLibrary>("SFXLibrary");
            return _cached;
        }
    }
}
