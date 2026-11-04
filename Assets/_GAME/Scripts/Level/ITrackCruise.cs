namespace Vesper.Level
{
    public interface ITrackCruise
    {
        float CruiseSpeed { get; }

        void SetTargetSpeed(float value);
    }
}
