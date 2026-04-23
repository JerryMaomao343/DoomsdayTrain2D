using DG.Tweening;
using UnityEngine;

public static class PlayModeStaticReset
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlayMode()
    {
        ResetProjectStatics();
        ResetDotweenStatics();
    }

    private static void ResetProjectStatics()
    {
        GameTimeScale.ResetStaticState();
        ResourceLedger.ResetStaticState();
        PowerGrid.ResetStaticState();
        EquipmentRegistry.ResetStaticState();

        TrainController.ResetSingletonForPlayMode();
        CombatObjectPool.ResetSingletonForPlayMode();
        EnemyRegistry.ResetSingletonForPlayMode();

        DoomsdayTrainSceneReferences.ResetStaticState();
        DialogueBubbleSystem.ResetStaticState();
        CharacterSelection.ResetStaticState();
        PooledOneShotAudioEmitter.ResetStaticState();
        Enemy.ResetStaticState();
        Projectile.ResetStaticState();
        FrostLensFeature.ResetStaticState();
    }

    private static void ResetDotweenStatics()
    {
        DOTween.Clear(true);
        DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
    }
}
