using UnityEngine;

namespace Vesper.Enemies
{
    public interface IDamageable
    {
        bool IsAlive { get; }

        void TakeDamage(float amount, Vector3 point, Vector3 direction);
    }

    public struct DraisineHitInfo
    {
        public Mutant mutant;
        public Vector3 position;
        public Vector3 direction;
        public float damage;
        public float side;
    }
}
