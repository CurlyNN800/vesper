namespace Vesper.Level
{
    public interface ITrackProgress
    {
        float GlobalDistance { get; }

        void PlaceAt(float globalDistance);
    }
}
