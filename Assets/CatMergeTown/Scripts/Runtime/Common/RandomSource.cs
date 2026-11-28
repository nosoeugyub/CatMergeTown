using System;

namespace CatMergeTown.Common
{
    /// <summary>
    /// 확률 판정용 난수 (M7 효율 증강 bonus_output·extra_recipe·merge_luck).
    /// 자동 테스트·재현을 위해 시드를 고정할 수 있다 (SeededRandom).
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>[0, 1) 실수.</summary>
        double NextDouble();

        /// <summary>[0, maxExclusive) 정수. maxExclusive 가 1 이하면 0.</summary>
        int Next(int maxExclusive);
    }

    /// <summary>System.Random 기반. seed 를 주면 같은 순서의 결과가 나온다.</summary>
    public sealed class SeededRandom : IRandomSource
    {
        private readonly Random _random;

        public int? Seed { get; }

        /// <param name="seed">null 이면 시간 기반(매번 다름).</param>
        public SeededRandom(int? seed = null)
        {
            Seed = seed;
            _random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public double NextDouble() => _random.NextDouble();

        public int Next(int maxExclusive) => maxExclusive <= 1 ? 0 : _random.Next(maxExclusive);
    }

    public static class RandomExtensions
    {
        /// <summary>pct% 확률로 true. pct ≤ 0 이면 난수를 쓰지 않고 false, ≥ 100 이면 true.</summary>
        public static bool RollPercent(this IRandomSource random, float pct)
        {
            if (pct <= 0f) return false;
            if (pct >= 100f) return true;
            return random.NextDouble() * 100d < pct;
        }
    }
}
