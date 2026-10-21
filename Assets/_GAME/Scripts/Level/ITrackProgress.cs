namespace Vesper.Level
{
    public interface ITrackProgress
    {
        float GlobalDistance { get; }

        float Speed { get; }

        void PlaceAt(float globalDistance);
    }
}
