namespace DoomsdayTrain2D.Runtime
{
    public interface ITrainThreatState2D
    {
        bool IsThreateningTrain { get; }
        TrainCarHealth2D ThreatenedCar { get; }
    }
}
