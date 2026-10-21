namespace Vesper.Level
{
    public interface ITrackSpeedLimit
    {
        void SetSpeedLimit(object source, float maxSpeed);

        void ClearSpeedLimit(object source);
    }
}
