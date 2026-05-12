using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(menuName = "Doomsday Train/Turret Weapon Profile 2D", fileName = "TurretWeaponProfile2D")]
    public sealed class TurretWeaponProfile2D : ScriptableObject
    {
        public enum FireLoopAudioType
        {
            MachineGun,
            EnergyGun
        }

        [Header("Projectile")]
        public Projectile2D bulletPrefab;
        [Min(0.01f)] public float fireInterval = 1f;
        [Min(1)] public int magazineSize = 50;
        [Min(0f)] public float reloadDuration = 1f;

        [Header("Targeting")]
        public bool prioritizeEliteTargets;
        [Min(0f)] public float eliteTargetScoreBonus = 10000f;
        [Min(0f)] public float trainThreatScoreBonus = 20000f;

        [Header("Audio")]
        public FireLoopAudioType fireLoopAudioType = FireLoopAudioType.MachineGun;

        [Header("Reload UI")]
        public UIReloadBubble2D reloadBubblePrefab;
    }
}
