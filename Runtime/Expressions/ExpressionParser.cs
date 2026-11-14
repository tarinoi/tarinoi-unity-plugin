using System.Collections.Generic;
using System.Text;

namespace Tarinoi.Expressions
{
    /// <summary>The outcome of parsing an expression: a tree, or the first error.</summary>
    public readonly struct ParseResult
    {
        public readonly ExprNode Ast;
        public readonly string Error;

        public ParseResult(ExprNode ast, string error)
        {
            Ast = ast;
            Error = error;
        }

        public bool Ok => Error == null;
    }

    /// <summary>
    /// Parses Tarinoi expression strings: conditions, output selectors, function-call
    /// fields, and the values inside a line's <c>{{ … }}</c>.
    /// </summary>
    /// <remarks>
    /// One grammar serves them all ("Writing your own integration" §5.1):
    /// <code>
    /// expression := unary ( binary-operator unary )*     by precedence, left-associative
    /// unary      := ( "!" | "-" ) unary | primary
    /// primary    := literal | reference | reference "(" [ expression ( "," expression )* ] ")"
    ///             | "(" expression ")"
    /// reference  := segment ( "." segment )*             segment: [A-Za-z0-9_$]+
    ///             | "Card." document-id                  the id may contain "-"
    /// literal    := "text" | 'text' | number | true | false | null     -1 is a number
    /// </code>
    /// Precedence, loosest first: <c>|| ??</c>, <c>&amp;&amp;</c>, <c>== !=</c>,
    /// <c>&lt; &lt;= &gt; &gt;=</c>, <c>+ -</c>, <c>* / %</c>.
    /// <para>
    /// The parser never logs or throws: it returns the first error as text, and the
    /// caller decides how, and how often, to report it.
    /// </para>
    /// </remarks>
    public static class ExpressionParser
    {
        static readonly Dictionary<string, int> Precedence = new Dictionary<string, int>
        {
            ["??"] = 1, ["||"] = 1,
            ["&&"] = 2,
            ["=="] = 3, ["!="] = 3,
            ["<"] = 4, ["<="] = 4, [">"] = 4, [">="] = 4,
            ["+"] = 5, ["-"] = 5,
            ["*"] = 6, ["/"] = 6, ["%"] = 6,
        };

        /// <summary>
        /// Parses an expression. An empty one is an error here; callers that treat an
        /// empty condition as unconditional check for it first.
        /// </summary>
        public static ParseResult Parse(string expr)
        {
            var error = ExpressionLexer.Tokenize(expr ?? "", out var tokens);
            if (error != null)
            {
                return new ParseResult(null, error);
            }

            if (tokens.Count == 0)
            {
                return new ParseResult(null, "empty expression");
            }

            var parser = new Parser(tokens);
            var ast = parser.Expression(1);
            if (parser.Error == null && !parser.AtEnd)
            {
                parser.Fail($"unexpected '{parser.PeekText}'");
            }

            return parser.Error != null ? new ParseResult(null, parser.Error) : new ParseResult(ast, null);
        }

        /// <summary>
        /// True when the node is a single call: what a function-call field or an output
        /// selector must be.
        /// </summary>
        public static bool IsCall(ExprNode node) => node is CallNode;

        // ---------------------------------------------------------------------
        // Lines
        // ---------------------------------------------------------------------

        /// <summary>
        /// Splits a line into literal text and <c>{{ … }}</c> values (§5.6). <c>\{{</c> is
        /// a literal <c>{{</c>. The first <c>}}</c> closes a value, even inside a quoted
        /// string; a <c>{{</c> before it means the earlier one was never closed.
        /// </summary>
        public static IReadOnlyList<LineSegment> ParseLine(string text)
        {
            var segments = new List<LineSegment>();
            var buf = new StringBuilder();
            text = text ?? "";
            var i = 0;
            while (i < text.Length)
            {
                if (string.CompareOrdinal(text, i, "\\{{", 0, 3) == 0)
                {
                    buf.Append("{{");
                    i += 3;
                    continue;
                }

                if (string.CompareOrdinal(text, i, "{{", 0, 2) != 0)
                {
                    buf.Append(text[i]);
                    i++;
                    continue;
                }

                if (buf.Length > 0)
                {
                    segments.Add(LineSegment.Literal(buf.ToString()));
                    buf.Clear();
                }

                var innerFrom = i + 2;
                var close = text.IndexOf("}}", innerFrom, System.StringComparison.Ordinal);
                var reopen = NextOpening(text, innerFrom);
                var closed = close != -1 && (reopen == -1 || close < reopen);
                var innerTo = closed ? close : reopen == -1 ? text.Length : reopen;
                var to = closed ? close + 2 : innerTo;
                var source = text.Substring(i, to - i);

                if (!closed)
                {
                    segments.Add(LineSegment.Value(source, null, "unclosed {{"));
                }
                else
                {
                    var parsed = Parse(text.Substring(innerFrom, innerTo - innerFrom));
                    segments.Add(LineSegment.Value(source, parsed.Ast, parsed.Error));
                }

                i = to;
            }

            if (buf.Length > 0)
            {
                segments.Add(LineSegment.Literal(buf.ToString()));
            }

            return segments;
        }

        /// <summary>Whether a line has any <c>{{ … }}</c> value, escaped ones aside.</summary>
        public static bool HasInterpolation(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("{{"))
            {
                return false;
            }

            foreach (var segment in ParseLine(text))
            {
                if (segment.IsValue)
                {
                    return true;
                }
            }

            return false;
        }

        static int NextOpening(string text, int from)
        {
            var at = text.IndexOf("{{", from, System.StringComparison.Ordinal);
            while (at > 0 && text[at - 1] == '\\')
            {
                at = text.IndexOf("{{", at + 1, System.StringComparison.Ordinal);
            }

            return at;
        }

        // ---------------------------------------------------------------------
        // Parser
        // ---------------------------------------------------------------------

        sealed class Parser
        {
            readonly List<Token> _tokens;
            int _pos;

            public string Error { get; private set; }

            public Parser(List<Token> tokens) => _tokens = tokens;

            public bool AtEnd => _pos >= _tokens.Count;

            public string PeekText => AtEnd ? "end of expression" : _tokens[_pos].Text;

            TokenKind? PeekKind => AtEnd ? (TokenKind?)null : _tokens[_pos].Kind;

            public void Fail(string message)
            {
                if (Error == null)
                {
                    Error = message;
                }
            }

            public ExprNode Expression(int minPrecedence)
            {
                var left = Unary();
                while (Error == null && PeekKind == TokenKind.Operator)
                {
                    var op = _tokens[_pos].Text;
                    var precedence = Precedence[op];
                    if (precedence < minPrecedence)
                    {
                        break;
                    }

                    _pos++;
                    var right = Expression(precedence + 1);
                    left = new BinaryNode(op, left, right);
                }

                return left;
            }

            ExprNode Unary()
            {
                if (PeekKind == TokenKind.Not || (PeekKind == TokenKind.Operator && _tokens[_pos].Text == "-"))
                {
                    var token = _tokens[_pos++];
                    if (token.Kind == TokenKind.Operator && PeekKind == TokenKind.Number && _tokens[_pos].From == token.To)
                    {
                        // -1 is a number, not the negation of one.
                        return new Literal(-_tokens[_pos++].Number);
                    }

                    return new UnaryNode(token.Kind == TokenKind.Not ? "!" : "-", Unary());
                }

                return Primary();
            }

            ExprNode Primary()
            {
                if (AtEnd)
                {
                    Fail("expected a value, got end of expression");
                    return null;
                }

                var token = _tokens[_pos];
                switch (token.Kind)
                {
                    case TokenKind.LParen:
                    {
                        _pos++;
                        var inner = Expression(1);
                        if (PeekKind == TokenKind.RParen)
                        {
                            _pos++;
                        }
                        else
                        {
                            Fail("unclosed '('");
                        }

                        return inner;
                    }
                    case TokenKind.String:
                        _pos++;
                        return new Literal(token.StringValue);
                    case TokenKind.Number:
                        _pos++;
                        return new Literal(token.Number);
                    case TokenKind.Path:
                        _pos++;
                        return Path(token);
                    default:
                        Fail($"expected a value, got '{token.Text}'");
                        return null;
                }
            }

            ExprNode Path(Token token)
            {
                var raw = token.Text;
                string[] segments = raw.StartsWith("Card.", System.StringComparison.Ordinal)
                    ? new[] { "Card", raw.Substring(5) }
                    : raw.Split('.');

                if (segments.Length == 1)
                {
                    switch (raw)
                    {
                        case "true": return new Literal(true);
                        case "false": return new Literal(false);
                        case "null": return new Literal(null);
                    }
                }

                foreach (var segment in segments)
                {
                    if (segment.Length == 0 || segment[0] == '$')
                    {
                        Fail($"incomplete reference '{raw}'");
                        return null;
                    }
                }

                if (PeekKind != TokenKind.LParen)
                {
                    return new RefNode(raw, segments);
                }

                _pos++; // (
                var args = new List<ExprNode>();
                if (PeekKind == TokenKind.RParen)
                {
                    _pos++;
                }
                else
                {
                    while (Error == null)
                    {
                        args.Add(Expression(1));
                        if (PeekKind == TokenKind.Comma)
                        {
                            _pos++;
                            continue;
                        }

                        if (PeekKind == TokenKind.RParen)
                        {
                            _pos++;
                            break;
                        }

                        Fail(AtEnd ? $"unclosed call to {raw}" : $"unexpected '{PeekText}' in call to {raw}");
                    }
                }

                if (segments.Length != 3 || segments[0] != "Fn")
                {
                    Fail($"{raw} is not a function");
                    return null;
                }

                return new CallNode(segments[1], segments[2], args);
            }
        }
    }
}
