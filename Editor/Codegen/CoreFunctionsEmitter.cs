using System;
using System.Collections.Generic;
using System.Linq;

namespace Tarinoi.Editor.Codegen
{
    /// <summary>
    /// Renders the reference implementation of Tarinoi's core functions — the built-in
    /// <c>Fn.tarinoi.*</c> set that in-app playback evaluates for real — as a C# class
    /// the game owns.
    /// </summary>
    /// <remarks>
    /// Codegen writes the result beside the generated bindings, once: the file is the
    /// game's to edit (a different variable store, savegame hooks, …) and is never
    /// overwritten. Deleting it gets a fresh copy on the next run.
    /// <para>
    /// The set is versioned. <see cref="Version"/> follows the public core functions
    /// document; the scaffold carries it as a constant so <see cref="BindingValidator"/>
    /// can report one rendered from an older set.
    /// </para>
    /// </remarks>
    public static class CoreFunctionsEmitter
    {
        /// <summary>
        /// Version of the core set this package scaffolds. Matches the version line in
        /// the public core functions document.
        /// </summary>
        public const string Version = "0.2.0";

        /// <summary>Identifier of the function collection holding the set: <c>Fn.tarinoi.*</c>.</summary>
        public const string Collection = "tarinoi";

        /// <summary>Name of the scaffolded class.</summary>
        public const string ClassName = "TarinoiCoreFunctions";

        /// <summary>File the scaffold is written to, inside the impl directory.</summary>
        public const string FileName = ClassName + ".cs";

        /// <summary>Name of the constant the scaffold carries its version in.</summary>
        public const string VersionConstant = "ScaffoldVersion";

        /// <summary>First line of every scaffold.</summary>
        public const string StampPrefix = "// Tarinoi core functions ";

        /// <summary>
        /// Author-facing order of the set: setters by type, then comparators by type.
        /// Functions outside the set follow, by name.
        /// </summary>
        public static readonly IReadOnlyList<string> Order = new[]
        {
            "SetFlag", "ClearFlag", "ToggleFlag", "SetFlagTo", "SetCounter", "IncrementCounter", "SetText",
            "FlagIsSet", "NumberEquals", "NumberAtLeast", "NumberGreaterThan", "NumberAtMost",
            "NumberLessThan", "StringEquals",
            "Min", "Max", "Clamp", "Abs", "Round", "RoundToPlaces", "Floor", "Ceiling", "Truncate",
            "Random", "RandomInteger", "Chance", "NumberToString", "StringToNumber",
            "CardVisited", "CardVisitCount",
        };

        sealed class Body
        {
            public string[] Args;
            public string Returns;
            public string Doc;
            public string Expression;
        }

        /// <summary>
        /// The reference bodies, keyed by function name. A declaration that does not match
        /// its entry by name and arity is not a core function this package knows, and gets
        /// an ordinary not-implemented stub.
        /// </summary>
        static readonly Dictionary<string, Body> Bodies = new Dictionary<string, Body>(StringComparer.Ordinal)
        {
            ["SetFlag"] = Mutator(new[] { "flagRef" }, "Set a flag.",
                "Write(flagRef, true)"),
            ["ClearFlag"] = Mutator(new[] { "flagRef" }, "Clear a flag.",
                "Write(flagRef, false)"),
            ["ToggleFlag"] = Mutator(new[] { "flagRef" }, "Toggle a flag: clear if set, set if unset.",
                "Write(flagRef, !Flag(flagRef))"),
            ["SetCounter"] = Mutator(new[] { "counterRef", "value" },
                "Set a counter to a value, which must be a number.",
                "Write(counterRef, Number(value))"),
            ["IncrementCounter"] = Mutator(new[] { "counterRef", "delta" },
                "Increment a counter by delta, which must be a number. Use negative numbers to "
                + "decrement. An unset counter is treated as a 0.",
                "Write(counterRef, Number(counterRef) + Number(delta))"),
            ["SetText"] = Mutator(new[] { "textRef", "value" },
                "Set a text variable to a value, which must be a string.",
                "Write(textRef, Text(value))"),
            ["FlagIsSet"] = Predicate(new[] { "flagRef" },
                "Returns true if the flag is set. An unset flag is treated as clear. Use the NOT "
                + "operator in conditions to negate.",
                "Flag(flagRef)"),
            ["NumberEquals"] = Predicate(new[] { "a", "b" },
                "Returns true if a and b equal each other. Both must be numbers. An unset counter "
                + "is treated as a 0. Use the NOT operator in conditions to negate.",
                "Number(a) == Number(b)"),
            ["NumberAtLeast"] = Predicate(new[] { "a", "b" },
                "Returns true if a >= b. Both must be numbers. An unset counter is treated as a 0.",
                "Number(a) >= Number(b)"),
            ["NumberGreaterThan"] = Predicate(new[] { "a", "b" },
                "Returns true if a > b. Both must be numbers. An unset counter is treated as a 0.",
                "Number(a) > Number(b)"),
            ["NumberAtMost"] = Predicate(new[] { "a", "b" },
                "Returns true if a <= b. Both must be numbers. An unset counter is treated as a 0.",
                "Number(a) <= Number(b)"),
            ["NumberLessThan"] = Predicate(new[] { "a", "b" },
                "Returns true if a < b. Both must be numbers. An unset counter is treated as a 0.",
                "Number(a) < Number(b)"),
            ["StringEquals"] = Predicate(new[] { "a", "b" },
                "Returns true if a and b equal each other. Both must be strings. An unset text "
                + "variable is treated as empty. Use the NOT operator in conditions to negate.",
                "Text(a) == Text(b)"),
            ["SetFlagTo"] = Mutator(new[] { "flagRef", "value" },
                "Set a flag to a value, which must be true or false.",
                "Write(flagRef, Flag(value))"),
            ["Min"] = Numeric(new[] { "a", "b" }, "Returns the smaller of a and b.",
                "System.Math.Min(Number(a), Number(b))"),
            ["Max"] = Numeric(new[] { "a", "b" }, "Returns the larger of a and b.",
                "System.Math.Max(Number(a), Number(b))"),
            ["Clamp"] = Numeric(new[] { "n", "min", "max" },
                "Returns n, raised to min if it is below it and lowered to max if it is above it.",
                "System.Math.Min(System.Math.Max(Number(n), Number(min)), Number(max))"),
            ["Abs"] = Numeric(new[] { "n" }, "Returns n without its sign: 3 for both 3 and -3.",
                "System.Math.Abs(Number(n))"),
            ["Round"] = Numeric(new[] { "n" },
                "Returns n rounded to the nearest whole number. Halves round away from zero: 2.5 "
                + "becomes 3, -2.5 becomes -3.",
                "RoundHalfAwayFromZero(Number(n), 0)"),
            ["RoundToPlaces"] = Numeric(new[] { "n", "places" },
                "Returns n rounded to the given number of decimal places, halves away from zero: "
                + "RoundToPlaces(2.345, 2) is 2.35.",
                "RoundTo(Number(n), places)"),
            ["Floor"] = Numeric(new[] { "n" }, "Returns n rounded down: 2.7 becomes 2, -2.3 becomes -3.",
                "System.Math.Floor(Number(n))"),
            ["Ceiling"] = Numeric(new[] { "n" }, "Returns n rounded up: 2.3 becomes 3, -2.7 becomes -2.",
                "NoNegativeZero(System.Math.Ceiling(Number(n)))"),
            ["Truncate"] = Numeric(new[] { "n" },
                "Returns the whole-number part of n, dropping the fraction: 2.7 becomes 2, -2.7 becomes -2.",
                "NoNegativeZero(System.Math.Truncate(Number(n)))"),
            ["Random"] = Numeric(new string[0],
                "Returns a random number from 0 up to, but not including, 1.",
                "Rng.NextDouble()"),
            ["RandomInteger"] = Numeric(new[] { "min", "max" },
                "Returns a random whole number from min to max, both included: RandomInteger(1, 6) rolls a die.",
                "RollInteger(Number(min), Number(max))"),
            ["Chance"] = Predicate(new[] { "probability" },
                "Returns true with the given probability, from 0 (never) to 1 (always): Chance(0.3) "
                + "is true 30% of the time.",
                "Rng.NextDouble() < Number(probability)"),
            ["NumberToString"] = new Body
            {
                Args = new[] { "n" }, Returns = "string",
                Doc = "Returns n as text, written the same way in every language: 4.5, never 4,5. "
                      + "Whole numbers have no decimals.",
                Expression = "Dispatcher.FormatNumber(Number(n))",
            },
            ["StringToNumber"] = Numeric(new[] { "s" },
                "Returns the number written in s, with a point for decimals: \"4.5\" gives 4.5. Text "
                + "that is not a number is an error.",
                "ParseNumber(Text(s))"),
            ["CardVisited"] = Predicate(new[] { "card" },
                "Returns true if the flow has passed through the card before, in this playthrough. "
                + "The current visit counts only once the flow leaves the card.",
                "VisitCount(card) > 0"),
            ["CardVisitCount"] = Numeric(new[] { "card" },
                "Returns how many times the flow has passed through the card, in this playthrough. "
                + "The current visit counts only once the flow leaves the card.",
                "VisitCount(card)"),
        };

        static Body Mutator(string[] args, string doc, string expression) =>
            new Body { Args = args, Returns = "void", Doc = doc, Expression = expression };

        static Body Predicate(string[] args, string doc, string expression) =>
            new Body { Args = args, Returns = "bool", Doc = doc, Expression = expression };

        static Body Numeric(string[] args, string doc, string expression) =>
            new Body { Args = args, Returns = "double", Doc = doc, Expression = expression };

        /// <summary>
        /// Renders the scaffold for the declarations synced in the <c>tarinoi</c> collection.
        /// </summary>
        /// <param name="unknown">
        /// Receives the declarations that got a stub instead of a body: not in the set, or
        /// with a different arity.
        /// </param>
        /// <param name="baseNamespace">
        /// Where the generated base class lives. Tests point this at a fixture; codegen
        /// leaves the default.
        /// </param>
        /// <param name="baseClass">The generated base class to derive from.</param>
        /// <param name="ns">
        /// A namespace to wrap the class in, or null for none: the scaffold is the game's
        /// code, and most Unity projects keep theirs in the global namespace.
        /// </param>
        public static string Render(IEnumerable<FunctionDecl> decls, string projectId, out List<string> unknown,
            string baseNamespace = CodeEmitter.Namespace, string baseClass = "TarinoiFunctions",
            string ns = null)
        {
            unknown = new List<string>();
            var w = new CodeEmitter.Writer();

            w.Line(StampPrefix + Version + " — reference implementation.");
            w.Line($"// Scaffolded by Tarinoi from the synced content of project '{projectId}'.");
            w.Line("//");
            w.Line("// This file is yours: edit it freely, regenerating never overwrites it. Delete");
            w.Line("// it to get a fresh copy the next time you regenerate bindings.");
            w.Line("//");
            w.Line($"// These are the Fn.{Collection}.* functions in-app playback evaluates for real.");
            w.Line("// Keep the same semantics — in particular the defaults for unset variables — so");
            w.Line("// that what an author verified in playback holds in the game.");
            w.Line();
            w.Line("using System.Globalization;");
            w.Line("using Tarinoi;");
            w.Line("using Tarinoi.Bindings;");
            w.Line($"using {baseNamespace};");
            w.Line("using UnityEngine.Scripting;");
            w.Line();

            if (ns != null)
            {
                w.Line($"namespace {ns}");
                w.Open();
            }

            w.Doc($"Tarinoi's core functions, callable as <c>Fn.{Collection}.*</c>.");
            w.Doc("Bind an instance under <c>\"" + Collection + "\"</c>: "
                  + $"<c>Registry.BindFunctions(\"{Collection}\", new {ClassName}())</c>. "
                  + "The quickstart component does this on its own.", "remarks");
            // Preserve: the quickstart finds this class reflectively, and nothing else
            // may reference it, so IL2CPP would otherwise strip it from a player build.
            w.Line("[Preserve]");
            w.Line($"public class {ClassName} : {baseClass}");
            w.Open();

            w.Doc("The version of the core set this file was scaffolded from.");
            w.Line($"public const string {VersionConstant} = {CodeNames.StringLiteral(Version)};");
            w.Line();

            foreach (var fn in Ordered(decls))
            {
                var member = CodeNames.Member(fn.Name);
                var parameters = fn.Args.Select(CodeNames.Parameter).ToList();

                if (!Bodies.TryGetValue(fn.Name, out var body) || body.Args.Length != fn.Args.Count)
                {
                    unknown.Add(fn.Name);
                    EmitStub(w, fn, member, parameters);
                    continue;
                }

                w.Doc(body.Doc);
                w.Line($"public override {body.Returns} {member}("
                       + string.Join(", ", parameters.Select(p => "object " + p)) + ") => "
                       + body.Expression + ";");
                w.Line();
            }

            EmitHelpers(w);

            w.Close();
            if (ns != null)
            {
                w.Close();
            }

            return w.ToString();
        }

        /// <summary>
        /// Reads the version a compiled scaffold carries, or "" when the type has none.
        /// </summary>
        public static string CompiledVersion(Type scaffold)
        {
            var field = scaffold?.GetField(VersionConstant);
            return field != null && field.IsLiteral ? field.GetRawConstantValue() as string ?? "" : "";
        }

        /// <summary>Whether the scaffold defines a function of this name itself.</summary>
        public static bool Overrides(Type scaffold, string member) =>
            scaffold.GetMethod(member,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.DeclaredOnly) != null;

        // -------------------------------------------------------------------------

        /// <summary>
        /// A declaration this package has no body for: the same not-implemented stub the
        /// generated base class carries, so the mismatch is loud at runtime too.
        /// </summary>
        static void EmitStub(CodeEmitter.Writer w, FunctionDecl fn, string member, List<string> parameters)
        {
            var signature = $"{fn.Name}({string.Join(", ", fn.Args)}) -> "
                            + (string.IsNullOrEmpty(fn.Returns) ? "void" : fn.Returns);
            w.Doc($"{signature} — not a core function this package knows; implement it.");

            var returnType = CodeTypes.ForReturn(fn.Returns);
            w.Line($"public override {returnType} {member}("
                   + string.Join(", ", parameters.Select(p => "object " + p)) + ")");
            w.Open();
            w.Line($"TarinoiLog.Error(\"{ClassName}.{member} is not implemented.\");");
            var defaultLiteral = CodeTypes.DefaultReturnLiteral(fn.Returns);
            if (defaultLiteral.Length > 0)
            {
                w.Line($"return {defaultLiteral};");
            }

            w.Close();
            w.Line();
        }

        /// <summary>
        /// The helpers every reference body calls. They turn the loosely typed values the
        /// dispatcher hands over into what the function needs, honouring the defaults for
        /// unset variables, and log rather than throw on a mismatch.
        /// </summary>
        static void EmitHelpers(CodeEmitter.Writer w)
        {
            w.Line("// -------------------------------------------------------------------------");
            w.Line("// Helpers. The dispatcher passes a Var.* argument as a VarRef so the function");
            w.Line("// can write through it, and anything else as a plain value. Unset variables");
            w.Line("// read as false / 0 / \"\", matching in-app playback. A value of the wrong type");
            w.Line("// is an authoring error: it is logged, and the default is used instead.");
            w.Line("// -------------------------------------------------------------------------");
            w.Line();

            w.Doc("Writes through a Var.* reference.");
            w.Line("static void Write(object reference, object value)");
            w.Open();
            w.Line("if (reference is VarRef variable)");
            w.Open();
            w.Line("variable.Value = value;");
            w.Line("return;");
            w.Close();
            w.Line();
            w.Line("TarinoiLog.Error($\"Core functions: expected a Var.* reference, got {Describe(reference)}.\");");
            w.Close();
            w.Line();

            w.Doc("Reads a boolean: a flag, or a literal.");
            w.Line("static bool Flag(object value)");
            w.Open();
            w.Line("switch (ValueConvert.Unwrap(value))");
            w.Open();
            w.Line("case null: return false;");
            w.Line("case bool flag: return flag;");
            w.Close();
            w.Line();
            w.Line("TarinoiLog.Error($\"Core functions: expected a boolean, got {Describe(value)}.\");");
            w.Line("return false;");
            w.Close();
            w.Line();

            w.Doc("Reads a number: a counter, a list item, or a literal.");
            w.Line("static double Number(object value)");
            w.Open();
            w.Line("switch (ValueConvert.Unwrap(value))");
            w.Open();
            w.Line("case null: return 0d;");
            w.Line("case string _:");
            w.Line("case bool _:");
            w.Line("    break;");
            w.Line("case System.IConvertible number:");
            w.Line("    return number.ToDouble(CultureInfo.InvariantCulture);");
            w.Close();
            w.Line();
            w.Line("TarinoiLog.Error($\"Core functions: expected a number, got {Describe(value)}.\");");
            w.Line("return 0d;");
            w.Close();
            w.Line();

            w.Doc("Reads a string: a text variable, a list item, or a literal.");
            w.Line("static string Text(object value)");
            w.Open();
            w.Line("switch (ValueConvert.Unwrap(value))");
            w.Open();
            w.Line("case null: return \"\";");
            w.Line("case string text: return text;");
            w.Close();
            w.Line();
            w.Line("TarinoiLog.Error($\"Core functions: expected a string, got {Describe(value)}.\");");
            w.Line("return \"\";");
            w.Close();
            w.Line();

            w.Line("static string Describe(object value) =>");
            w.Line("    value is VarRef variable");
            w.Line("        ? $\"{variable} = {variable.Value ?? \"unset\"}\"");
            w.Line("        : $\"{value ?? \"null\"} ({value?.GetType().Name ?? \"null\"})\";");
            w.Line();

            w.Doc("Rounds half away from zero to <c>places</c> decimals: 2.5 → 3, -2.5 → -3, 2.345 at 2 "
                  + "places → 2.35. The scaled value is first cut to 15 significant digits, so the "
                  + "binary representation of the input doesn't decide a half (2.345 * 100 is "
                  + "234.49999999999997).");
            w.Line("static double RoundHalfAwayFromZero(double n, int places)");
            w.Open();
            w.Line("var factor = System.Math.Pow(10, places);");
            w.Line("var scaled = double.Parse((System.Math.Abs(n) * factor).ToString(\"G15\", CultureInfo.InvariantCulture),");
            w.Line("    CultureInfo.InvariantCulture);");
            w.Line("return NoNegativeZero(System.Math.Sign(n) * System.Math.Round(scaled, System.MidpointRounding.AwayFromZero) / factor);");
            w.Close();
            w.Line();

            w.Doc("RoundToPlaces: <c>places</c> must be a whole number, 0 or more.");
            w.Line("static double RoundTo(double n, object places)");
            w.Open();
            w.Line("var count = Number(places);");
            w.Line("if (count != System.Math.Floor(count) || count < 0)");
            w.Open();
            w.Line("TarinoiLog.Error($\"Core functions: RoundToPlaces needs a whole number of places, 0 or more, not {Describe(places)}.\");");
            w.Line("return 0d;");
            w.Close();
            w.Line();
            w.Line("return RoundHalfAwayFromZero(n, (int)count);");
            w.Close();
            w.Line();

            w.Line("static double NoNegativeZero(double x) => x == 0 ? 0d : x;");
            w.Line();

            w.Doc("The random numbers behind Random, RandomInteger and Chance. Replace it to seed the "
                  + "rolls, or to use your game's own generator.");
            w.Line("protected static System.Random Rng = new System.Random();");
            w.Line();

            w.Doc("A whole number from min to max, both included, whichever order they come in.");
            w.Line("static double RollInteger(double min, double max)");
            w.Open();
            w.Line("var low = System.Math.Ceiling(System.Math.Min(min, max));");
            w.Line("var high = System.Math.Floor(System.Math.Max(min, max));");
            w.Line("if (high < low)");
            w.Open();
            w.Line("TarinoiLog.Error($\"Core functions: no whole number lies between {min} and {max}.\");");
            w.Line("return 0d;");
            w.Close();
            w.Line();
            w.Line("return low + System.Math.Floor(Rng.NextDouble() * (high - low + 1));");
            w.Close();
            w.Line();

            w.Doc("StringToNumber: an optional sign, digits with a point for decimals, an optional exponent.");
            w.Line("static double ParseNumber(string text)");
            w.Open();
            w.Line("text = text.Trim();");
            w.Line("if (!System.Text.RegularExpressions.Regex.IsMatch(text, @\"^[+-]?(\\d+(\\.\\d*)?|\\.\\d+)([eE][+-]?\\d+)?$\"))");
            w.Open();
            w.Line("TarinoiLog.Error($\"Core functions: not a number: \\\"{text}\\\".\");");
            w.Line("return 0d;");
            w.Close();
            w.Line();
            w.Line("return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);");
            w.Close();
            w.Line();

            w.Line("// -------------------------------------------------------------------------");
            w.Line("// Visit counts, for CardVisited and CardVisitCount. They come from the");
            w.Line("// runtime, which counts a visit each time the flow leaves a card; set Visits to");
            w.Line("// read them from somewhere else.");
            w.Line("// -------------------------------------------------------------------------");
            w.Line();
            w.Doc("Where visit counts come from: <see cref=\"TarinoiRuntime.Instance\"/> when null.");
            w.Line("public IVisitCounts Visits { get; set; }");
            w.Line();
            w.Doc("The visit count of a card argument: <c>Card.&lt;document id&gt;</c> arrives as the "
                  + "id, <c>Card.CurrentContextCard</c> as the card itself.");
            w.Line("int VisitCount(object card)");
            w.Open();
            w.Line("var visits = Visits ?? TarinoiRuntime.Instance;");
            w.Line("var cardId = card is string id ? id : card != null && !(card is VarRef) ? visits.ContextCardId : null;");
            w.Line("if (string.IsNullOrEmpty(cardId))");
            w.Open();
            w.Line("TarinoiLog.Error($\"Core functions: not a card: {Describe(card)}.\");");
            w.Line("return 0;");
            w.Close();
            w.Line();
            w.Line("return visits.GetVisitCount(cardId);");
            w.Close();
        }

        static IEnumerable<FunctionDecl> Ordered(IEnumerable<FunctionDecl> decls)
        {
            int Rank(string name)
            {
                var index = Order.ToList().IndexOf(name);
                return index == -1 ? Order.Count : index;
            }

            return decls.OrderBy(d => Rank(d.Name)).ThenBy(d => d.Name, StringComparer.Ordinal);
        }
    }
}
