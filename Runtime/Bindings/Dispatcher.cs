using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Tarinoi.Expressions;

namespace Tarinoi.Bindings
{
    /// <summary>
    /// Evaluates authored expressions against the game's bindings: conditions, output
    /// selectors, function-call fields, and the values in a line's <c>{{ … }}</c>.
    /// </summary>
    /// <remarks>
    /// The evaluation rules are "Writing your own integration" §5.1 and §5.6:
    /// <list type="bullet">
    /// <item>Numbers are floating point; <c>/</c> and <c>%</c> by zero are errors; <c>%</c>
    /// takes the sign of the dividend. <c>+</c> adds numbers or joins two strings.
    /// Nothing converts between types.</item>
    /// <item><c>&amp;&amp;</c> and <c>||</c> short-circuit. <c>a || b</c> is <c>a</c> when
    /// it is truthy, else <c>b</c>; <c>a ?? b</c> is <c>b</c> only when <c>a</c> is null.
    /// In a line both also fall back when <c>a</c> can't be resolved.</item>
    /// <item>Nothing here throws. An error is an authoring mistake: it is logged once
    /// per expression and the dialogue carries on — a condition is false, a call is
    /// skipped, a line's value renders empty.</item>
    /// </list>
    /// Function arguments: a bare <c>Var.*</c> reference passes as a <see cref="VarRef"/>
    /// so the function can write through it; <c>Card.CurrentContextCard</c> passes the
    /// card being evaluated; <c>Card.&lt;document id&gt;</c> passes the id; anything
    /// else passes as its value.
    /// </remarks>
    public sealed class Dispatcher
    {
        readonly BindingRegistry _registry;
        readonly Dictionary<string, ParseResult> _cache = new Dictionary<string, ParseResult>();
        readonly Dictionary<string, IReadOnlyList<LineSegment>> _lineCache =
            new Dictionary<string, IReadOnlyList<LineSegment>>();
        readonly HashSet<string> _reported = new HashSet<string>();

        Dictionary<string, List<JObject>> _lists = new Dictionary<string, List<JObject>>();
        IReadOnlyDictionary<string, string> _variableTypes = new Dictionary<string, string>();
        IReadOnlyDictionary<string, string> _functionEffects = new Dictionary<string, string>();
        IReadOnlyDictionary<string, EntityEntry> _entities = new Dictionary<string, EntityEntry>();
        JObject _contextCard = new JObject();

        /// <summary>An entity and its template, for <c>Ent.*</c> references.</summary>
        public sealed class EntityEntry
        {
            /// <summary>The entity document: <c>{ "identifier", "payload" }</c>.</summary>
            public JObject Document;

            /// <summary>The entity template's payload.</summary>
            public JObject Template;
        }

        /// <summary>The failure of an evaluation, carried up the tree in place of a value.</summary>
        sealed class EvalError
        {
            public readonly string Message;

            public EvalError(string message) => Message = message;
        }

        public Dispatcher(BindingRegistry registry)
        {
            _registry = registry;
        }

        /// <summary>
        /// Replaces the authored list data behind <c>Ls.*</c>. Called after configuration
        /// and after every sync, so lists always reflect current content.
        /// </summary>
        public void SetLists(Dictionary<string, List<JObject>> lists)
        {
            _lists = lists ?? new Dictionary<string, List<JObject>>();
        }

        /// <summary>
        /// Declared variable types, <c>"collection.name"</c> → data type, so an unset
        /// variable reads as <c>""</c>, <c>0</c> or <c>false</c> in operators and lines.
        /// </summary>
        public void SetVariableTypes(IReadOnlyDictionary<string, string> types)
        {
            _variableTypes = types ?? new Dictionary<string, string>();
        }

        /// <summary>
        /// Declared function effects, <c>"collection.name"</c> → effect. A line calls only
        /// functions declared <c>pure</c>.
        /// </summary>
        public void SetFunctionEffects(IReadOnlyDictionary<string, string> effects)
        {
            _functionEffects = effects ?? new Dictionary<string, string>();
        }

        /// <summary>Entities for <c>Ent.*</c>, keyed <c>"template/group/identifier"</c>.</summary>
        public void SetEntities(IReadOnlyDictionary<string, EntityEntry> entities)
        {
            _entities = entities ?? new Dictionary<string, EntityEntry>();
        }

        /// <summary>Sets the card being evaluated: what <c>Card.CurrentContextCard</c> names.</summary>
        public void SetContextCard(JObject card, string cardId = "")
        {
            _contextCard = card ?? new JObject();
            ContextCardId = cardId ?? "";
        }

        /// <summary>The document id of the card being evaluated.</summary>
        public string ContextCardId { get; private set; } = "";

        // ---------------------------------------------------------------------
        // Public evaluation
        // ---------------------------------------------------------------------

        /// <summary>
        /// Evaluates a condition. Empty → true. A condition that fails to parse or to
        /// evaluate, or that isn't true or false, is logged once and is false.
        /// </summary>
        public bool EvalCondition(string expr)
        {
            if (string.IsNullOrWhiteSpace(expr))
            {
                return true;
            }

            var ast = Ast(expr);
            if (ast == null)
            {
                return false;
            }

            var value = Eval(ast, false);
            if (value is EvalError error)
            {
                Report(expr, $"condition '{expr}' failed: {error.Message} — treated as false");
                return false;
            }

            if (!(value is bool b))
            {
                Report(expr, $"condition '{expr}' is {Describe(value)}, not true or false — treated as false");
                return false;
            }

            return b;
        }

        /// <summary>
        /// Evaluates a function-call field or an output selector: a single call. Returns
        /// its result, or null when it can't be made (logged once).
        /// </summary>
        public object EvalCall(string expr)
        {
            var ast = Ast(expr);
            if (ast == null)
            {
                return null;
            }

            if (!(ast is CallNode))
            {
                Report(expr, $"'{expr}' is not a single function call — skipped");
                return null;
            }

            return ValueOrReport(expr, Eval(ast, false), "call");
        }

        /// <summary>
        /// Evaluates an output selector (§5.5). A single call gives the call's result; any
        /// other expression is a condition, so true or false. Returns null when it can't be
        /// evaluated, or when a condition isn't true or false (logged once).
        /// </summary>
        public object EvalSelector(string expr)
        {
            var ast = Ast(expr);
            if (ast == null)
            {
                return null;
            }

            if (ast is CallNode)
            {
                return EvalCall(expr);
            }

            var value = Eval(ast, false);
            if (value is EvalError error)
            {
                Report(expr, $"output selector '{expr}' failed: {error.Message}");
                return null;
            }

            if (!(value is bool))
            {
                Report(expr, $"output selector '{expr}' is {Describe(value)}, not true or false");
                return null;
            }

            return value;
        }

        /// <summary>
        /// Whether every function an expression calls is bound: whether an output selector
        /// can route at all. Text that doesn't parse counts as bound, so that evaluating it
        /// reports the error.
        /// </summary>
        public bool SelectorBound(string expr)
        {
            var parsed = Parsed(expr);
            return !parsed.Ok || CallsBound(parsed.Ast);
        }

        bool CallsBound(ExprNode node)
        {
            switch (node)
            {
                case CallNode call:
                    var impl = _registry.GetFunctions(call.Collection);
                    if (impl == null || !impl.HasFunction(call.Name))
                    {
                        return false;
                    }

                    foreach (var arg in call.Args)
                    {
                        if (!CallsBound(arg))
                        {
                            return false;
                        }
                    }

                    return true;
                case UnaryNode unary:
                    return CallsBound(unary.Operand);
                case BinaryNode binary:
                    return CallsBound(binary.Left) && CallsBound(binary.Right);
                default:
                    return true;
            }
        }

        /// <summary>Evaluates any expression and returns its value; null when it fails.</summary>
        public object EvalValue(string expr)
        {
            if (string.IsNullOrWhiteSpace(expr))
            {
                return null;
            }

            var ast = Ast(expr);
            return ast == null ? null : ValueOrReport(expr, Eval(ast, false), "expression");
        }

        /// <summary>Whether an expression is a single call to a bound, callable function.</summary>
        public bool HasCall(string expr)
        {
            if (string.IsNullOrEmpty(expr) || !(Parsed(expr).Ast is CallNode call))
            {
                return false;
            }

            var impl = _registry.GetFunctions(call.Collection);
            return impl != null && impl.HasFunction(call.Name);
        }

        /// <summary>
        /// Whether the whole string is one <c>Fn.*</c> call: what makes a card's data value
        /// a side effect (§5.4). Never logs; a line that merely mentions <c>Fn.</c> is text.
        /// </summary>
        public bool IsCallExpression(string expr)
        {
            if (expr == null || !expr.TrimStart().StartsWith("Fn.", StringComparison.Ordinal))
            {
                return false;
            }

            var parsed = Parsed(expr);
            return parsed.Ok && parsed.Ast is CallNode;
        }

        /// <summary>
        /// Renders a line's <c>{{ … }}</c> values (§5.6). A value with a syntax error shows
        /// as written; one that resolves to nothing renders empty. Each problem is logged
        /// once.
        /// </summary>
        public string RenderLine(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("{{"))
            {
                return text ?? "";
            }

            if (!_lineCache.TryGetValue(text, out var segments))
            {
                segments = ExpressionParser.ParseLine(text);
                _lineCache[text] = segments;
            }

            var sb = new StringBuilder();
            foreach (var segment in segments)
            {
                if (!segment.IsValue)
                {
                    sb.Append(segment.Text);
                    continue;
                }

                if (segment.Error != null)
                {
                    Report("line:" + segment.Text, $"line value {segment.Text}: {segment.Error} — shown as written");
                    sb.Append(segment.Text);
                    continue;
                }

                var value = Eval(segment.Expression, true);
                if (value is EvalError error)
                {
                    Report("line:" + segment.Text, $"line value {segment.Text} did not resolve: {error.Message}");
                    continue;
                }

                sb.Append(ToText(value));
            }

            return sb.ToString();
        }

        /// <summary>
        /// How a value renders in a line: strings as they are, numbers in their shortest
        /// round-trip invariant form (<c>7</c>, <c>0.5</c>), booleans as <c>true</c> and
        /// <c>false</c>, anything else as empty.
        /// </summary>
        public static string ToText(object value)
        {
            value = Normalize(value);
            switch (value)
            {
                case string s: return s;
                case bool b: return b ? "true" : "false";
                case double d: return FormatNumber(d);
                default: return "";
            }
        }

        /// <summary>
        /// The shortest decimal that reads back as the same number, with <c>.</c> for the
        /// point whatever the locale, and no decimals on whole numbers.
        /// </summary>
        public static string FormatNumber(double n)
        {
            if (double.IsNaN(n))
            {
                return "NaN";
            }

            if (double.IsInfinity(n))
            {
                return n > 0 ? "Infinity" : "-Infinity";
            }

            if (n == 0)
            {
                return "0";
            }

            for (var precision = 15; precision <= 17; precision++)
            {
                var s = n.ToString("G" + precision, CultureInfo.InvariantCulture);
                if (double.Parse(s, CultureInfo.InvariantCulture) == n)
                {
                    return s;
                }
            }

            return n.ToString("R", CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------------
        // Parsing and reporting
        // ---------------------------------------------------------------------

        ParseResult Parsed(string expr)
        {
            if (!_cache.TryGetValue(expr, out var parsed))
            {
                parsed = ExpressionParser.Parse(expr);
                _cache[expr] = parsed;
            }

            return parsed;
        }

        /// <summary>The tree of an expression, or null after logging its syntax error once.</summary>
        ExprNode Ast(string expr)
        {
            var parsed = Parsed(expr ?? "");
            if (!parsed.Ok)
            {
                Report(expr ?? "", $"can't parse '{expr}': {parsed.Error}");
                return null;
            }

            return parsed.Ast;
        }

        object ValueOrReport(string expr, object value, string what)
        {
            if (value is EvalError error)
            {
                Report(expr, $"{what} '{expr}' failed: {error.Message}");
                return null;
            }

            return value;
        }

        void Report(string key, string message)
        {
            if (_reported.Add(key))
            {
                TarinoiLog.Error("Dispatcher: " + message);
            }
        }

        // ---------------------------------------------------------------------
        // Evaluation
        // ---------------------------------------------------------------------

        object Eval(ExprNode node, bool line)
        {
            switch (node)
            {
                case Literal l:
                    return l.Value;
                case RefNode r:
                    return ReadRef(r, line);
                case CallNode c:
                    return Call(c, line);
                case UnaryNode u:
                    return Unary(u, line);
                case BinaryNode b:
                    return Binary(b, line);
                default:
                    return new EvalError("malformed expression");
            }
        }

        object Unary(UnaryNode node, bool line)
        {
            var value = Eval(node.Operand, line);
            if (value is EvalError)
            {
                return value;
            }

            if (node.Op == "!")
            {
                return value is bool b ? (object)!b : TypeError("!", "a boolean", value);
            }

            return value is double d ? (object)-d : TypeError("-", "a number", value);
        }

        object Binary(BinaryNode node, bool line)
        {
            var op = node.Op;
            if (op == "||" || op == "??")
            {
                var left = Eval(node.Left, line);
                if (left is EvalError)
                {
                    return line ? Eval(node.Right, line) : left;
                }

                var useRight = op == "??" ? left == null : !IsTruthy(left);
                return useRight ? Eval(node.Right, line) : left;
            }

            if (op == "&&")
            {
                var left = Eval(node.Left, line);
                if (left is EvalError)
                {
                    return left;
                }

                if (!(left is bool lb))
                {
                    return TypeError(op, "a boolean", left);
                }

                if (!lb)
                {
                    return false;
                }

                var right = Eval(node.Right, line);
                if (right is EvalError)
                {
                    return right;
                }

                return right is bool ? right : TypeError(op, "a boolean", right);
            }

            var a = Eval(node.Left, line);
            if (a is EvalError)
            {
                return a;
            }

            var b = Eval(node.Right, line);
            if (b is EvalError)
            {
                return b;
            }

            switch (op)
            {
                case "==":
                case "!=":
                {
                    if (TypeOf(a) != TypeOf(b))
                    {
                        return new EvalError($"{op} needs two values of the same type, not {TypeOf(a)} and {TypeOf(b)}");
                    }

                    var same = Equals(a, b);
                    return op == "==" ? same : !same;
                }
                case "+" when a is string || b is string:
                    if (TypeOf(a) != TypeOf(b))
                    {
                        return new EvalError($"+ needs two values of the same type, not {TypeOf(a)} and {TypeOf(b)}");
                    }

                    return (string)a + (string)b;
            }

            if (!(a is double x))
            {
                return TypeError(op, "a number", a);
            }

            if (!(b is double y))
            {
                return TypeError(op, "a number", b);
            }

            switch (op)
            {
                case "+": return x + y;
                case "-": return x - y;
                case "*": return x * y;
                case "/":
                case "%":
                    if (y == 0)
                    {
                        return new EvalError($"division by zero: {op}");
                    }

                    // C#'s % on doubles takes the sign of the dividend, as Tarinoi's does.
                    return op == "/" ? x / y : x % y;
                case "<": return x < y;
                case "<=": return x <= y;
                case ">": return x > y;
                case ">=": return x >= y;
                default: return new EvalError($"unsupported operator {op}");
            }
        }

        /// <summary>
        /// The value of a reference used as a value: an operand, a line's value, or a
        /// non-variable argument.
        /// </summary>
        object ReadRef(RefNode node, bool line)
        {
            var seg = node.Segments;
            switch (seg[0])
            {
                case "Var":
                {
                    var reference = VarRefOf(node);
                    if (reference is EvalError)
                    {
                        return reference;
                    }

                    var value = Normalize(((VarRef)reference).Value);
                    if (value == null && _variableTypes.TryGetValue(seg[1] + "." + seg[2], out var type))
                    {
                        value = UnsetValue(type);
                    }

                    return value;
                }
                case "Ls":
                    return seg.Count == 4
                        ? ResolveListOption(seg[1], seg[2], seg[3])
                        : new EvalError($"malformed list reference {node.Path}");
                case "Ent":
                    if (seg.Count < EntityFields.EntitySegments)
                    {
                        return new EvalError($"malformed entity reference {node.Path}");
                    }

                    if (seg.Count > EntityFields.EntitySegments)
                    {
                        return EntityField(node);
                    }

                    if (line)
                    {
                        var entry = Entity(node);
                        return entry is EntityEntry e ? Normalize(e.Document["payload"]?["label"]) : entry;
                    }

                    return EntityValue(node);
                case "Card":
                    return line ? new EvalError($"a card is not a value to show: {node.Path}") : CardValue(seg);
                default:
                    return new EvalError($"unknown reference {node.Path}");
            }
        }

        object VarRefOf(RefNode node)
        {
            var seg = node.Segments;
            if (seg.Count != 3)
            {
                return new EvalError($"malformed variable reference {node.Path}");
            }

            var impl = _registry.GetVariables(seg[1]);
            return impl == null
                ? (object)new EvalError($"no bindings registered for variable collection '{seg[1]}'")
                : new VarRef(impl, seg[1], seg[2]);
        }

        object CardValue(IReadOnlyList<string> seg)
        {
            if (seg[1] == "CurrentContextCard")
            {
                return _contextCard;
            }

            return seg[1].Length == 0 ? (object)new EvalError("malformed card reference") : seg[1];
        }

        object Call(CallNode node, bool line)
        {
            var impl = _registry.GetFunctions(node.Collection);
            if (impl == null)
            {
                return new EvalError($"no bindings registered for function collection '{node.Collection}'");
            }

            if (!impl.HasFunction(node.Name))
            {
                return new EvalError($"function '{node.Path}' is not implemented — regenerate your bindings if it was added recently");
            }

            if (line && (!_functionEffects.TryGetValue(node.Collection + "." + node.Name, out var effect) || effect != "pure"))
            {
                return new EvalError($"{node.Path} is not declared pure, so a line doesn't call it");
            }

            var args = new object[node.Args.Count];
            for (var i = 0; i < args.Length; i++)
            {
                var arg = node.Args[i];
                object value;
                if (arg is RefNode r && r.Prefix == "Var")
                {
                    value = VarRefOf(r);
                }
                else if (arg is RefNode c && c.Prefix == "Card")
                {
                    value = CardValue(c.Segments);
                }
                else if (arg is RefNode e && e.Prefix == "Ent" && e.Segments.Count == EntityFields.EntitySegments)
                {
                    value = EntityValue(e);
                }
                else
                {
                    value = Eval(arg, line);
                }

                if (value is EvalError)
                {
                    return value;
                }

                args[i] = value;
            }

            if (TarinoiLog.Level <= TarinoiLogLevel.Debug)
            {
                TarinoiLog.Debug($"→ {node.Path}(" + string.Join(", ", args.Select(a => a?.ToString() ?? "null")) + ")");
            }

            if (!impl.TryInvoke(node.Name, args, out var result))
            {
                return new EvalError($"could not call '{node.Path}'");
            }

            TarinoiLog.Debug($"  ← {result ?? "null"}");
            return Normalize(result);
        }

        object ResolveListOption(string collection, string list, string key)
        {
            if (!_lists.TryGetValue(collection + "/" + list, out var options))
            {
                return new EvalError($"no list 'Ls.{collection}.{list}' in the synced content");
            }

            foreach (var option in options)
            {
                if ((string)option["key"] == key)
                {
                    // Newer content uses option_value; older content used value.
                    return Normalize(option["option_value"] ?? option["value"]);
                }
            }

            return new EvalError($"list 'Ls.{collection}.{list}' has no option '{key}'");
        }

        object Entity(RefNode node)
        {
            var seg = node.Segments;
            return _entities.TryGetValue($"{seg[1]}/{seg[2]}/{seg[3]}", out var entry)
                ? (object)entry
                : new EvalError($"no entity {string.Join(".", seg.Take(EntityFields.EntitySegments))}");
        }

        /// <summary>
        /// An entity as an argument: the game's bound entity collection for the group if
        /// it has one, otherwise the synced entity payload.
        /// </summary>
        object EntityValue(RefNode node)
        {
            var impl = _registry.GetEntities(node.Segments[2]);
            if (impl != null)
            {
                return impl.GetEntity(node.Segments[3]);
            }

            var entry = Entity(node);
            return entry is EntityEntry e ? e.Document["payload"] : entry;
        }

        object EntityField(RefNode node)
        {
            var entry = Entity(node);
            if (!(entry is EntityEntry e))
            {
                return entry;
            }

            var field = node.Segments.Skip(EntityFields.EntitySegments).ToList();
            var type = EntityFields.Type(e.Template, field);
            if (type.Issue != null)
            {
                return new EvalError($"{node.Path}: {type.Issue}");
            }

            if (!EntityFields.TryRead(e.Document, field, out var token, out var error))
            {
                return new EvalError($"{node.Path}: {error}");
            }

            var value = Normalize(token);
            if (value == null || (type.ListRef && value is string empty && empty.Length == 0))
            {
                return null;
            }

            if (!type.ListRef)
            {
                return value;
            }

            var ls = value.ToString().Split('.');
            return ls.Length == 4 && ls[0] == "Ls"
                ? ResolveListOption(ls[1], ls[2], ls[3])
                : new EvalError($"{node.Path} holds '{value}', not a list reference");
        }

        // ---------------------------------------------------------------------
        // Values
        // ---------------------------------------------------------------------

        static object UnsetValue(string dataType)
        {
            switch (dataType)
            {
                case "string": return "";
                case "number": return 0d;
                case "boolean": return false;
                default: return null;
            }
        }

        /// <summary>
        /// Plain CLR values for evaluation: numbers as <c>double</c>, JSON scalars
        /// unwrapped, a <see cref="VarRef"/> read.
        /// </summary>
        static object Normalize(object value)
        {
            value = VarRef.Resolve(value);
            if (value is JValue jv)
            {
                value = jv.Value;
            }

            switch (value)
            {
                case JToken token when token.Type == JTokenType.Null:
                    return null;
                case double _:
                case bool _:
                case string _:
                case null:
                    return value;
                case float f: return (double)f;
                case long l: return (double)l;
                case int i: return (double)i;
                case short s: return (double)s;
                case decimal m: return (double)m;
                default: return value;
            }
        }

        /// <summary>Truthiness for the <c>||</c> fallback: <c>""</c>, 0, false and null are falsy.</summary>
        internal static bool IsTruthy(object value)
        {
            switch (Normalize(value))
            {
                case null: return false;
                case bool b: return b;
                case double d: return d != 0;
                case string s: return s.Length > 0;
                default: return true;
            }
        }

        static string TypeOf(object value)
        {
            switch (value)
            {
                case null: return "unset";
                case bool _: return "boolean";
                case double _: return "number";
                case string _: return "string";
                default: return "object";
            }
        }

        static EvalError TypeError(string op, string expected, object value) =>
            new EvalError($"{op} needs {expected}, not {TypeOf(value)}");

        static string Describe(object value) => $"{value ?? "null"} ({TypeOf(value)})";
    }
}
