// Tarinoi core functions 0.2.0 — reference implementation.
// Scaffolded by Tarinoi from the synced content of project 'fixture'.
//
// This file is yours: edit it freely, regenerating never overwrites it. Delete
// it to get a fresh copy the next time you regenerate bindings.
//
// These are the Fn.tarinoi.* functions in-app playback evaluates for real.
// Keep the same semantics — in particular the defaults for unset variables — so
// that what an author verified in playback holds in the game.

using System.Globalization;
using Tarinoi;
using Tarinoi.Bindings;
using Tarinoi.Tests.Fixtures;
using UnityEngine.Scripting;

namespace Tarinoi.Tests.Fixtures
{
    /// <summary>Tarinoi's core functions, callable as <c>Fn.tarinoi.*</c>.</summary>
    /// <remarks>Bind an instance under <c>"tarinoi"</c>: <c>Registry.BindFunctions("tarinoi", new TarinoiCoreFunctions())</c>. The quickstart component does this on its own.</remarks>
    [Preserve]
    public class TarinoiCoreFunctions : TarinoiFunctions
    {
        /// <summary>The version of the core set this file was scaffolded from.</summary>
        public const string ScaffoldVersion = "0.2.0";

        /// <summary>Set a flag.</summary>
        public override void SetFlag(object flagRef) => Write(flagRef, true);

        /// <summary>Clear a flag.</summary>
        public override void ClearFlag(object flagRef) => Write(flagRef, false);

        /// <summary>Toggle a flag: clear if set, set if unset.</summary>
        public override void ToggleFlag(object flagRef) => Write(flagRef, !Flag(flagRef));

        /// <summary>Set a flag to a value, which must be true or false.</summary>
        public override void SetFlagTo(object flagRef, object value) => Write(flagRef, Flag(value));

        /// <summary>Set a counter to a value, which must be a number.</summary>
        public override void SetCounter(object counterRef, object value) => Write(counterRef, Number(value));

        /// <summary>Increment a counter by delta, which must be a number. Use negative numbers to decrement. An unset counter is treated as a 0.</summary>
        public override void IncrementCounter(object counterRef, object delta) => Write(counterRef, Number(counterRef) + Number(delta));

        /// <summary>Set a text variable to a value, which must be a string.</summary>
        public override void SetText(object textRef, object value) => Write(textRef, Text(value));

        /// <summary>Returns true if the flag is set. An unset flag is treated as clear. Use the NOT operator in conditions to negate.</summary>
        public override bool FlagIsSet(object flagRef) => Flag(flagRef);

        /// <summary>Returns true if a and b equal each other. Both must be numbers. An unset counter is treated as a 0. Use the NOT operator in conditions to negate.</summary>
        public override bool NumberEquals(object a, object b) => Number(a) == Number(b);

        /// <summary>Returns true if a >= b. Both must be numbers. An unset counter is treated as a 0.</summary>
        public override bool NumberAtLeast(object a, object b) => Number(a) >= Number(b);

        /// <summary>Returns true if a > b. Both must be numbers. An unset counter is treated as a 0.</summary>
        public override bool NumberGreaterThan(object a, object b) => Number(a) > Number(b);

        /// <summary>Returns true if a <= b. Both must be numbers. An unset counter is treated as a 0.</summary>
        public override bool NumberAtMost(object a, object b) => Number(a) <= Number(b);

        /// <summary>Returns true if a < b. Both must be numbers. An unset counter is treated as a 0.</summary>
        public override bool NumberLessThan(object a, object b) => Number(a) < Number(b);

        /// <summary>Returns true if a and b equal each other. Both must be strings. An unset text variable is treated as empty. Use the NOT operator in conditions to negate.</summary>
        public override bool StringEquals(object a, object b) => Text(a) == Text(b);

        /// <summary>Returns the smaller of a and b.</summary>
        public override double Min(object a, object b) => System.Math.Min(Number(a), Number(b));

        /// <summary>Returns the larger of a and b.</summary>
        public override double Max(object a, object b) => System.Math.Max(Number(a), Number(b));

        /// <summary>Returns n, raised to min if it is below it and lowered to max if it is above it.</summary>
        public override double Clamp(object n, object min, object max) => System.Math.Min(System.Math.Max(Number(n), Number(min)), Number(max));

        /// <summary>Returns n without its sign: 3 for both 3 and -3.</summary>
        public override double Abs(object n) => System.Math.Abs(Number(n));

        /// <summary>Returns n rounded to the nearest whole number. Halves round away from zero: 2.5 becomes 3, -2.5 becomes -3.</summary>
        public override double Round(object n) => RoundHalfAwayFromZero(Number(n), 0);

        /// <summary>Returns n rounded to the given number of decimal places, halves away from zero: RoundToPlaces(2.345, 2) is 2.35.</summary>
        public override double RoundToPlaces(object n, object places) => RoundTo(Number(n), places);

        /// <summary>Returns n rounded down: 2.7 becomes 2, -2.3 becomes -3.</summary>
        public override double Floor(object n) => System.Math.Floor(Number(n));

        /// <summary>Returns n rounded up: 2.3 becomes 3, -2.7 becomes -2.</summary>
        public override double Ceiling(object n) => NoNegativeZero(System.Math.Ceiling(Number(n)));

        /// <summary>Returns the whole-number part of n, dropping the fraction: 2.7 becomes 2, -2.7 becomes -2.</summary>
        public override double Truncate(object n) => NoNegativeZero(System.Math.Truncate(Number(n)));

        /// <summary>Returns a random number from 0 up to, but not including, 1.</summary>
        public override double Random() => Rng.NextDouble();

        /// <summary>Returns a random whole number from min to max, both included: RandomInteger(1, 6) rolls a die.</summary>
        public override double RandomInteger(object min, object max) => RollInteger(Number(min), Number(max));

        /// <summary>Returns true with the given probability, from 0 (never) to 1 (always): Chance(0.3) is true 30% of the time.</summary>
        public override bool Chance(object probability) => Rng.NextDouble() < Number(probability);

        /// <summary>Returns n as text, written the same way in every language: 4.5, never 4,5. Whole numbers have no decimals.</summary>
        public override string NumberToString(object n) => Dispatcher.FormatNumber(Number(n));

        /// <summary>Returns the number written in s, with a point for decimals: "4.5" gives 4.5. Text that is not a number is an error.</summary>
        public override double StringToNumber(object s) => ParseNumber(Text(s));

        /// <summary>Returns true if the flow has passed through the card before, in this playthrough. The current visit counts only once the flow leaves the card.</summary>
        public override bool CardVisited(object card) => VisitCount(card) > 0;

        /// <summary>Returns how many times the flow has passed through the card, in this playthrough. The current visit counts only once the flow leaves the card.</summary>
        public override double CardVisitCount(object card) => VisitCount(card);

        // -------------------------------------------------------------------------
        // Helpers. The dispatcher passes a Var.* argument as a VarRef so the function
        // can write through it, and anything else as a plain value. Unset variables
        // read as false / 0 / "", matching in-app playback. A value of the wrong type
        // is an authoring error: it is logged, and the default is used instead.
        // -------------------------------------------------------------------------

        /// <summary>Writes through a Var.* reference.</summary>
        static void Write(object reference, object value)
        {
            if (reference is VarRef variable)
            {
                variable.Value = value;
                return;
            }

            TarinoiLog.Error($"Core functions: expected a Var.* reference, got {Describe(reference)}.");
        }

        /// <summary>Reads a boolean: a flag, or a literal.</summary>
        static bool Flag(object value)
        {
            switch (ValueConvert.Unwrap(value))
            {
                case null: return false;
                case bool flag: return flag;
            }

            TarinoiLog.Error($"Core functions: expected a boolean, got {Describe(value)}.");
            return false;
        }

        /// <summary>Reads a number: a counter, a list item, or a literal.</summary>
        static double Number(object value)
        {
            switch (ValueConvert.Unwrap(value))
            {
                case null: return 0d;
                case string _:
                case bool _:
                    break;
                case System.IConvertible number:
                    return number.ToDouble(CultureInfo.InvariantCulture);
            }

            TarinoiLog.Error($"Core functions: expected a number, got {Describe(value)}.");
            return 0d;
        }

        /// <summary>Reads a string: a text variable, a list item, or a literal.</summary>
        static string Text(object value)
        {
            switch (ValueConvert.Unwrap(value))
            {
                case null: return "";
                case string text: return text;
            }

            TarinoiLog.Error($"Core functions: expected a string, got {Describe(value)}.");
            return "";
        }

        static string Describe(object value) =>
            value is VarRef variable
                ? $"{variable} = {variable.Value ?? "unset"}"
                : $"{value ?? "null"} ({value?.GetType().Name ?? "null"})";

        /// <summary>Rounds half away from zero to <c>places</c> decimals: 2.5 → 3, -2.5 → -3, 2.345 at 2 places → 2.35. The scaled value is first cut to 15 significant digits, so the binary representation of the input doesn't decide a half (2.345 * 100 is 234.49999999999997).</summary>
        static double RoundHalfAwayFromZero(double n, int places)
        {
            var factor = System.Math.Pow(10, places);
            var scaled = double.Parse((System.Math.Abs(n) * factor).ToString("G15", CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture);
            return NoNegativeZero(System.Math.Sign(n) * System.Math.Round(scaled, System.MidpointRounding.AwayFromZero) / factor);
        }

        /// <summary>RoundToPlaces: <c>places</c> must be a whole number, 0 or more.</summary>
        static double RoundTo(double n, object places)
        {
            var count = Number(places);
            if (count != System.Math.Floor(count) || count < 0)
            {
                TarinoiLog.Error($"Core functions: RoundToPlaces needs a whole number of places, 0 or more, not {Describe(places)}.");
                return 0d;
            }

            return RoundHalfAwayFromZero(n, (int)count);
        }

        static double NoNegativeZero(double x) => x == 0 ? 0d : x;

        /// <summary>The random numbers behind Random, RandomInteger and Chance. Replace it to seed the rolls, or to use your game's own generator.</summary>
        protected static System.Random Rng = new System.Random();

        /// <summary>A whole number from min to max, both included, whichever order they come in.</summary>
        static double RollInteger(double min, double max)
        {
            var low = System.Math.Ceiling(System.Math.Min(min, max));
            var high = System.Math.Floor(System.Math.Max(min, max));
            if (high < low)
            {
                TarinoiLog.Error($"Core functions: no whole number lies between {min} and {max}.");
                return 0d;
            }

            return low + System.Math.Floor(Rng.NextDouble() * (high - low + 1));
        }

        /// <summary>StringToNumber: an optional sign, digits with a point for decimals, an optional exponent.</summary>
        static double ParseNumber(string text)
        {
            text = text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"^[+-]?(\d+(\.\d*)?|\.\d+)([eE][+-]?\d+)?$"))
            {
                TarinoiLog.Error($"Core functions: not a number: \"{text}\".");
                return 0d;
            }

            return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // -------------------------------------------------------------------------
        // Visit counts, for CardVisited and CardVisitCount. They come from the
        // runtime, which counts a visit each time the flow leaves a card; set Visits to
        // read them from somewhere else.
        // -------------------------------------------------------------------------

        /// <summary>Where visit counts come from: <see cref="TarinoiRuntime.Instance"/> when null.</summary>
        public IVisitCounts Visits { get; set; }

        /// <summary>The visit count of a card argument: <c>Card.&lt;document id&gt;</c> arrives as the id, <c>Card.CurrentContextCard</c> as the card itself.</summary>
        int VisitCount(object card)
        {
            var visits = Visits ?? TarinoiRuntime.Instance;
            var cardId = card is string id ? id : card != null && !(card is VarRef) ? visits.ContextCardId : null;
            if (string.IsNullOrEmpty(cardId))
            {
                TarinoiLog.Error($"Core functions: not a card: {Describe(card)}.");
                return 0;
            }

            return visits.GetVisitCount(cardId);
        }
    }
}
