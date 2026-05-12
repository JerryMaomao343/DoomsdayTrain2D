namespace DoomsdayTrain2D.Runtime
{
    public static class TurretAudioUtility2D
    {
        public static void SetFireLoop(TurretWeaponProfile2D.FireLoopAudioType audioType, bool active)
        {
            switch (audioType)
            {
                case TurretWeaponProfile2D.FireLoopAudioType.EnergyGun:
                    RuntimeAudioSystem2D.SetEnergyGunFiring(active);
                    break;
                default:
                    RuntimeAudioSystem2D.SetMachineGunFiring(active);
                    break;
            }
        }

        public static void PlayReload(TurretWeaponProfile2D.FireLoopAudioType audioType)
        {
            switch (audioType)
            {
                case TurretWeaponProfile2D.FireLoopAudioType.EnergyGun:
                    RuntimeAudioSystem2D.PlayEnergyGunReload();
                    break;
                default:
                    RuntimeAudioSystem2D.PlayMachineGunReload();
                    break;
            }
        }
    }
}
