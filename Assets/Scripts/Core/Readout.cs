using System;
using System.Globalization;
using System.Text;

namespace Ironclad.Core
{
    /// <summary>
    /// How Ironclad prints its numbers: steel and scrip on a gauge (three figures and a unit letter, never rounded up
    /// past what the player holds) and how long until something is ready.
    /// </summary>
    public static class Readout
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly char[] Units = { 'K', 'M', 'B', 'T' };

        /// <summary>The unit letter(s) for 1000^power: K, M, B, T, then two letters aa..zz for the very long runs.</summary>
        static string Unit(int power)
        {
            if (power <= Units.Length) return Units[power - 1].ToString();
            int past = power - Units.Length - 1;
            var sb = new StringBuilder(2);
            sb.Append((char)('a' + (past / 26) % 26)).Append((char)('a' + past % 26));
            return sb.ToString();
        }

        /// <summary>999 stays "999"; 1234 is "1.23K"; 15 600 000 is "15.6M". Cut, never rounded up.</summary>
        public static string Count(double amount)
        {
            if (double.IsNaN(amount) || double.IsInfinity(amount)) return "0";
            bool below = amount < 0;
            double a = below ? -amount : amount;
            string body;
            if (a < 1000)
                body = ((long)Math.Floor(a)).ToString(Inv);
            else
            {
                int power = 0;
                double m = a;
                while (m >= 1000) { m /= 1000; power++; }
                int decimals = m < 10 ? 2 : m < 100 ? 1 : 0;
                double step = Math.Pow(10, decimals);
                double cut = Math.Floor(m * step + 1e-9) / step;
                body = cut.ToString(decimals == 0 ? "0" : decimals == 1 ? "0.#" : "0.##", Inv) + Unit(power);
            }
            return below ? "-" + body : body;
        }

        /// <summary>A wait as the depot board shows it: "45s", "3m 20s", "2h 05m", "1d 4h".</summary>
        public static string Clock(double seconds)
        {
            long left = seconds > 0 ? (long)Math.Ceiling(seconds) : 0;
            long d = left / 86400, h = left % 86400 / 3600, m = left % 3600 / 60, s = left % 60;
            if (d > 0) return d.ToString(Inv) + "d " + h.ToString(Inv) + "h";
            if (h > 0) return h.ToString(Inv) + "h " + m.ToString("00", Inv) + "m";
            if (m > 0) return m.ToString(Inv) + "m " + s.ToString("00", Inv) + "s";
            return s.ToString(Inv) + "s";
        }
    }
}
