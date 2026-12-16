namespace Game.Core.Randomness
{
    /// <summary>Random source for game rules. Seedable so battles and tests are reproducible.</summary>
    public interface IGameRandom
    {
        /// <summary>Uniform in [0, 1).</summary>
        float NextFloat();

        /// <summary>Uniform integer in [0, maxExclusive).</summary>
        int Next(int maxExclusive);
    }

    public sealed class SeededRandom : IGameRandom
    {
        private readonly System.Random _random;

        public SeededRandom(int seed)
        {
            _random = new System.Random(seed);
        }

        public float NextFloat()
        {
            return (float)_random.NextDouble();
        }

        public int Next(int maxExclusive)
        {
            return _random.Next(maxExclusive);
        }
    }
}
