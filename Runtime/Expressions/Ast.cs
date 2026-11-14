using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Tarinoi.Expressions
{
    /// <summary>
    /// A parsed Tarinoi expression.
    /// </summary>
    /// <remarks>
    /// The Godot plugin represents these as untyped dictionaries keyed by a
    /// <c>"type"</c> string. Here they are real types, so the evaluator dispatches on
    /// the node class and the compiler catches a malformed tree rather than a
    /// null-key lookup at runtime.
    /// </remarks>
    public abstract class ExprNode
    {
    }

    /// <summary>
    /// A literal: a <c>bool</c>, a <c>double</c> (every Tarinoi number is floating
    /// point), a <c>string</c>, or <c>null</c>.
    /// </summary>
    public sealed class Literal : ExprNode
    {
        public readonly object Value;

        public Literal(object value) => Value = value;

        public override string ToString()
        {
            switch (Value)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                default: return $"\"{Value}\"";
            }
        }
    }

    /// <summary>
    /// A reference: <c>Var.group.name</c>, <c>Ls.group.list.key</c>,
    /// <c>Ent.template.group.entity</c> and its fields, <c>Card.CurrentContextCard</c>
    /// or <c>Card.&lt;document id&gt;</c>.
    /// </summary>
    public sealed class RefNode : ExprNode
    {
        /// <summary>The reference as written.</summary>
        public readonly string Path;

        /// <summary>
        /// Its dot-separated segments. A card reference has two: <c>Card</c> and the
        /// name or document id, which may itself contain characters other references
        /// can't.
        /// </summary>
        public readonly IReadOnlyList<string> Segments;

        public RefNode(string path, IReadOnlyList<string> segments)
        {
            Path = path;
            Segments = segments;
        }

        /// <summary>The first segment: <c>Var</c>, <c>Ls</c>, <c>Ent</c> or <c>Card</c>.</summary>
        public string Prefix => Segments[0];

        public override string ToString() => Path;
    }

    /// <summary>A call to a game-provided function: <c>Fn.collection.Name(args)</c>.</summary>
    public sealed class CallNode : ExprNode
    {
        public readonly string Collection;
        public readonly string Name;
        public readonly IReadOnlyList<ExprNode> Args;

        public CallNode(string collection, string name, IReadOnlyList<ExprNode> args)
        {
            Collection = collection;
            Name = name;
            Args = args;
        }

        public string Path => $"Fn.{Collection}.{Name}";

        public override string ToString() =>
            $"{Path}({string.Join(", ", Args.Select(a => a.ToString()))})";
    }

    /// <summary><c>!operand</c> or <c>-operand</c>.</summary>
    public sealed class UnaryNode : ExprNode
    {
        public readonly string Op;
        public readonly ExprNode Operand;

        public UnaryNode(string op, ExprNode operand)
        {
            Op = op;
            Operand = operand;
        }

        public override string ToString() => $"{Op}{Operand}";
    }

    /// <summary>A binary operator, from <c>*</c> to <c>??</c>.</summary>
    public sealed class BinaryNode : ExprNode
    {
        public readonly string Op;
        public readonly ExprNode Left;
        public readonly ExprNode Right;

        public BinaryNode(string op, ExprNode left, ExprNode right)
        {
            Op = op;
            Left = left;
            Right = right;
        }

        public override string ToString() => $"({Left} {Op} {Right})";
    }

    /// <summary>A piece of a line: literal text, or a <c>{{ … }}</c> value.</summary>
    public sealed class LineSegment
    {
        /// <summary>True for a <c>{{ … }}</c> value, false for literal text.</summary>
        public readonly bool IsValue;

        /// <summary>
        /// For text, the text with <c>\{{</c> escapes resolved; for a value, the
        /// interpolation as written, braces included.
        /// </summary>
        public readonly string Text;

        /// <summary>The parsed value, or null when <see cref="Error"/> is set.</summary>
        public readonly ExprNode Expression;

        /// <summary>The syntax error in a value, or null.</summary>
        public readonly string Error;

        LineSegment(bool isValue, string text, ExprNode expression, string error)
        {
            IsValue = isValue;
            Text = text;
            Expression = expression;
            Error = error;
        }

        public static LineSegment Literal(string text) => new LineSegment(false, text, null, null);

        public static LineSegment Value(string source, ExprNode expression, string error) =>
            new LineSegment(true, source, expression, error);
    }
}
