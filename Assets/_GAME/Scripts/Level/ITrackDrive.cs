namespace Vesper.Level
{
    public interface ITrackDrive
    {
        float BrakeAmount { get; }

        void Push(float impulse);

        void SetBrake(float amount);
    }
}
