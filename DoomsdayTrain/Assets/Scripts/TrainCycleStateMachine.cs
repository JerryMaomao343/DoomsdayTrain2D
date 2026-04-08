using System;

public sealed class TrainCycleStateMachine
{
    public TrainCycleState CurrentState { get; private set; }

    public TrainCycleStateMachine(bool startsMoving)
    {
        CurrentState = startsMoving ? TrainCycleState.Moving : TrainCycleState.Stopped;
    }

    public bool TryBeginBraking(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState == TrainCycleState.Braking || CurrentState == TrainCycleState.Stopped || CurrentState == TrainCycleState.Countdown)
            return false;

        CurrentState = TrainCycleState.Braking;
        return true;
    }

    public bool TryMarkStopped(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Braking)
            return false;

        CurrentState = TrainCycleState.Stopped;
        return true;
    }

    public bool TryBeginCountdown(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Stopped)
            return false;

        CurrentState = TrainCycleState.Countdown;
        return true;
    }

    public bool TryCancelCountdown(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Countdown)
            return false;

        CurrentState = TrainCycleState.Stopped;
        return true;
    }

    public bool TryBeginDeparture(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Countdown)
            return false;

        CurrentState = TrainCycleState.Departing;
        return true;
    }

    public bool TryMarkMoving(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Departing && CurrentState != TrainCycleState.CleanupPending)
            return false;

        CurrentState = TrainCycleState.Moving;
        return true;
    }

    public bool TryBeginCleanup(out TrainCycleState previousState)
    {
        previousState = CurrentState;
        if (CurrentState != TrainCycleState.Departing && CurrentState != TrainCycleState.Moving)
            return false;

        CurrentState = TrainCycleState.CleanupPending;
        return true;
    }
}
