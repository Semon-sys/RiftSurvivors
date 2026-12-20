namespace RiftSurvivors.Systems
{
    /// <summary>Per-run state with a seeded RNG so a run is reproducible (and testable).</summary>
    public sealed class RunState
    {
        public RunState(int seed)
        {
            Seed = seed;
            Rng = new System.Random(seed);
        }

        public int Seed { get; }
        public System.Random Rng { get; }
        public int Kills { get; private set; }
        public float Time { get; private set; }
        public int SilverEarned { get; private set; }

        public int NextInt(int maxExclusive) => Rng.Next(maxExclusive);
        public float NextFloat() => (float)Rng.NextDouble();

        public void AddKill() => Kills++;
        public void AddTime(float dt) => Time += dt;
        public void AddSilver(int amount)
        {
            if (amount > 0) SilverEarned += amount;
        }
    }
}
