using Ironclad.Core;

namespace Ironclad.Tests
{
    /// <summary>Test sessions on a stopped clock: a fresh save whose "now" is a fixed moment in November 2023.</summary>
    public static class Bench
    {
        public const double FixedNow = 1_700_000_000;

        public static Railroad New(double now = FixedNow)
        {
            var frozen = now;
            return new Railroad(Waybill.New()) { WallClock = () => frozen };
        }
    }
}
